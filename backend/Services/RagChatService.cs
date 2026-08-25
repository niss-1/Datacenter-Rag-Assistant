using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Models;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Services;

/// <summary>
/// RAG pipeline: retrieval → (no context? skip LLM) → prompt → Ollama streaming → sources.
/// </summary>
public class RagChatService
{
    private readonly RetrievalService _retrieval;
    private readonly OllamaService _ollama;
    private readonly RagOptions _options;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<RagChatService> _logger;
    private string? _systemPrompt;

    public RagChatService(
        RetrievalService retrieval,
        OllamaService ollama,
        IOptions<RagOptions> options,
        IWebHostEnvironment env,
        ILogger<RagChatService> logger)
    {
        _retrieval = retrieval;
        _ollama = ollama;
        _options = options.Value;
        _env = env;
        _logger = logger;
    }

    private string GetSystemPrompt()
    {
        if (_systemPrompt is not null)
            return _systemPrompt;

        var path = Path.Combine(_env.ContentRootPath, "Prompts", "SystemPrompt.txt");
        _systemPrompt = File.Exists(path)
            ? File.ReadAllText(path)
            : "Sen teknik bir asistansın. Sadece verilen CONTEXT'e dayanarak cevap ver. Bilgi uydurma.";

        return _systemPrompt;
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        string question,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            yield return EncodeEvent("error", new { message = "Soru boş olamaz." });
            yield break;
        }

        RetrievalOutcome? outcome = null;
        string? error = null;

        try
        {
            outcome = await _retrieval.SearchDetailedAsync(question, ct: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Retrieval / hazırlık hatası");
            error = "Local AI modeline bağlanılamadı. Lütfen Ollama'nın çalıştığından emin olun.";
        }

        if (error is not null)
        {
            yield return EncodeEvent("error", new { message = error });
            yield break;
        }

        // Sadece kabul edilen kaynaklar — reddedilenler frontend'e gitmez
        yield return EncodeEvent("sources", outcome!.Accepted);

        if (!outcome.HasRelevantContext)
        {
            // Ollama'ya istek YOK — kontrollü cevap (tek seferde)
            var answer = _options.NoContextAnswer;
            _logger.LogInformation("LLM SKIPPED — no relevant context. Answer={Answer}", answer);
            yield return EncodeEvent("no_context", new
            {
                hasRelevantContext = false,
                answer,
                sources = Array.Empty<object>()
            });
            yield return EncodeEvent("done", new { hasRelevantContext = false });
            yield break;
        }

        var userPrompt = new StringBuilder()
            .AppendLine("Aşağıda soruyla ilgili bilgi notları var. Bunları yalnızca bilgi kaynağı olarak kullan.")
            .AppendLine("Sana verilen bağlamı (context) sadece bilgi almak için kullan. Yanıtında asla \"CONTEXT\", \"Kaynak 1\", \"---\" gibi başlık veya etiketleri tekrarlama.")
            .AppendLine("Sorulan soruyla doğrudan eşleşen bağlamı kullan; doğrudan ilgili değilse alakasız bilgileri sıralama.")
            .AppendLine("Sadece notlardaki ham teknik bilgiyi aktar; yorumlama ve tekrar etme.")
            .AppendLine("Soru kapsamı genişse adımları tekrarsız yaz; dar ise kısa tut.")
            .AppendLine("'Bulunamadı' deme (notlarda ilgili bilgi varken). Yanıtı yöneticiye doğrudan ve akıcı teknik dilde yaz.")
            .AppendLine()
            .AppendLine("BİLGİ NOTLARI:")
            .AppendLine(outcome.Context)
            .AppendLine()
            .AppendLine("SORU:")
            .AppendLine(question)
            .ToString();

        await foreach (var item in _ollama.ChatStreamAsync(GetSystemPrompt(), userPrompt, ct))
        {
            yield return EncodeEvent("token", new { content = item });
        }

        yield return EncodeEvent("done", new { hasRelevantContext = true });
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string EncodeEvent(string type, object data) =>
        JsonSerializer.Serialize(new { type, data }, JsonOpts) + "\n";
}
