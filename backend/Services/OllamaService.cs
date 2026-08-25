using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DatacenterRag.Api.Configuration;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Ollama ile tüm iletişimi yönetir: durum, embedding, chat, streaming, warm-up.
/// </summary>
public class OllamaService
{
    private readonly HttpClient _http;
    private readonly RagOptions _options;
    private readonly ILogger<OllamaService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public OllamaService(HttpClient http, IOptions<RagOptions> options, ILogger<OllamaService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_options.OllamaBaseUrl.TrimEnd('/') + "/");
        _http.Timeout = TimeSpan.FromMinutes(10);
    }

    public async Task<(bool Connected, HashSet<string> Models)> GetStatusAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("api/tags", ct);
            if (!response.IsSuccessStatusCode)
                return (false, []);

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (doc.RootElement.TryGetProperty("models", out var arr))
            {
                foreach (var m in arr.EnumerateArray())
                {
                    if (m.TryGetProperty("name", out var name))
                        models.Add(name.GetString() ?? "");
                }
            }

            return (true, models);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ollama bağlantı kontrolü başarısız");
            return (false, []);
        }
    }

    public bool HasModel(HashSet<string> models, string modelName)
    {
        if (models.Contains(modelName))
            return true;

        // "nomic-embed-text:latest" vs "nomic-embed-text"
        var baseName = modelName.Contains(':') ? modelName : modelName + ":latest";
        if (models.Contains(baseName))
            return true;

        return models.Any(m =>
            m.Equals(modelName, StringComparison.OrdinalIgnoreCase) ||
            m.StartsWith(modelName + ":", StringComparison.OrdinalIgnoreCase) ||
            (modelName.Contains(':') && m.StartsWith(modelName.Split(':')[0] + ":", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Modeli RAM'de tutmak için keep_alive ile kısa bir generate çağrısı yapar.
    /// </summary>
    public async Task WarmUpAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Ollama model warm-up başlıyor: {Model}", _options.OllamaModel);

            var payload = new
            {
                model = _options.OllamaModel,
                prompt = "Merhaba",
                stream = false,
                keep_alive = _options.KeepAlive,
                options = new { num_predict = 1 }
            };

            using var response = await _http.PostAsJsonAsync("api/generate", payload, JsonOptions, ct);
            response.EnsureSuccessStatusCode();

            // Embedding modelini de ısıt
            _ = await CreateEmbeddingAsync("warmup", ct);

            _logger.LogInformation("Ollama warm-up tamamlandı (keep_alive={KeepAlive})", _options.KeepAlive);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ollama warm-up başarısız — uygulama yine de başlayacak");
        }
    }

    public async Task<float[]> CreateEmbeddingAsync(string text, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        var payload = new
        {
            model = _options.OllamaEmbeddingModel,
            input = text,
            keep_alive = _options.KeepAlive
        };

        using var response = await _http.PostAsJsonAsync("api/embed", payload, JsonOptions, ct);
        if (!response.IsSuccessStatusCode)
        {
            // Eski Ollama sürümleri için /api/embeddings fallback
            var legacy = new { model = _options.OllamaEmbeddingModel, prompt = text, keep_alive = _options.KeepAlive };
            using var legacyResponse = await _http.PostAsJsonAsync("api/embeddings", legacy, JsonOptions, ct);
            legacyResponse.EnsureSuccessStatusCode();
            await using var legacyStream = await legacyResponse.Content.ReadAsStreamAsync(ct);
            using var legacyDoc = await JsonDocument.ParseAsync(legacyStream, cancellationToken: ct);
            var legacyEmb = legacyDoc.RootElement.GetProperty("embedding").EnumerateArray()
                .Select(x => (float)x.GetDouble()).ToArray();
            LogPerf("Embedding", sw.ElapsedMilliseconds);
            return legacyEmb;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        float[] embedding;
        if (doc.RootElement.TryGetProperty("embeddings", out var embeddings) &&
            embeddings.ValueKind == JsonValueKind.Array &&
            embeddings.GetArrayLength() > 0)
        {
            embedding = embeddings[0].EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
        }
        else if (doc.RootElement.TryGetProperty("embedding", out var single))
        {
            embedding = single.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
        }
        else
        {
            throw new InvalidOperationException("Ollama embedding yanıtı beklenen formatta değil.");
        }

        LogPerf("Embedding", sw.ElapsedMilliseconds);
        return embedding;
    }

    /// <summary>
    /// Chat completion'ı token token stream eder (NDJSON).
    /// </summary>
    public async IAsyncEnumerable<string> ChatStreamAsync(
        string systemPrompt,
        string userPrompt,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var payload = new
        {
            model = _options.OllamaModel,
            stream = true,
            keep_alive = _options.KeepAlive,
            options = new
            {
                num_predict = _options.MaxOutputTokens,
                temperature = 0.1,
                repeat_penalty = 1.2,
                top_p = 0.9
            },
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };

        var sw = Stopwatch.StartNew();
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        var firstToken = true;

        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null)
                break;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var content))
            {
                var token = content.GetString();
                if (!string.IsNullOrEmpty(token))
                {
                    if (firstToken)
                    {
                        LogPerf("LLM First Token", sw.ElapsedMilliseconds);
                        firstToken = false;
                    }

                    yield return token;
                }
            }

            if (doc.RootElement.TryGetProperty("done", out var done) && done.GetBoolean())
            {
                LogPerf("LLM Total", sw.ElapsedMilliseconds);
                if (doc.RootElement.TryGetProperty("done_reason", out var reason))
                {
                    var reasonText = reason.GetString() ?? "";
                    _logger.LogInformation("[LLM DoneReason] {Reason}", reasonText);
                    // length = token limiti doldu; cevap yarıda kesilmiş olabilir
                    if (reasonText.Equals("length", StringComparison.OrdinalIgnoreCase) &&
                        _options.EnablePerformanceLogs)
                    {
                        _logger.LogWarning(
                            "Ollama çıktısı token limitine takıldı (num_predict={Max}). Cevap yarıda kalmış olabilir.",
                            _options.MaxOutputTokens);
                    }
                }

                yield break;
            }
        }
    }

    private void LogPerf(string label, long ms)
    {
        if (_options.EnablePerformanceLogs)
            _logger.LogInformation("[{Label}] {Ms} ms", label, ms);
    }
}
