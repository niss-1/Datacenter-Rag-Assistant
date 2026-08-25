using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Models;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Query embedding → cosine → MinSimilarity → (opsiyonel lexical yardımcı) → Top-K.
/// TOP_K yalnızca eşiği geçen sonuçların üst sınırıdır.
/// </summary>
public class RetrievalService
{
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "nedir", "ne", "icin", "için", "nasil", "nasıl", "ile", "bir", "bu", "su", "şu",
        "ve", "veya", "gibi", "kadar", "daha", "en", "mi", "mı", "mu", "mü", "de", "da",
        "ki", "of", "the", "a", "an", "is", "are", "what", "how", "why", "hangi", "var",
        "yok", "olan", "olarak", "gore", "göre", "ise", "işe", "yarar", "hakkinda", "hakkında"
    };

    private readonly EmbeddingService _embedding;
    private readonly EmbeddingCacheService _cache;
    private readonly RagOptions _options;
    private readonly ILogger<RetrievalService> _logger;
    private readonly IHostEnvironment _env;

    public RetrievalService(
        EmbeddingService embedding,
        EmbeddingCacheService cache,
        IOptions<RagOptions> options,
        ILogger<RetrievalService> logger,
        IHostEnvironment env)
    {
        _embedding = embedding;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
        _env = env;
    }

    public async Task<(IReadOnlyList<SearchResultDto> Results, string Context)> SearchAsync(
        string query,
        int? topK = null,
        CancellationToken ct = default)
    {
        var outcome = await SearchDetailedAsync(query, topK, ct);
        return (outcome.Accepted, outcome.Context);
    }

    public async Task<RetrievalOutcome> SearchDetailedAsync(
        string query,
        int? topK = null,
        CancellationToken ct = default)
    {
        var k = Math.Max(1, topK ?? _options.TopK);
        var queryTokens = ExtractQueryTokens(query);

        var swEmbed = Stopwatch.StartNew();
        var queryVector = await _embedding.EmbedAsync(query, ct);
        swEmbed.Stop();

        _logger.LogInformation(
            "[RAG] Query embedding OK — model={Model} dim={Dim} ms={Ms}",
            _options.OllamaEmbeddingModel,
            queryVector.Length,
            swEmbed.ElapsedMilliseconds);

        var swRet = Stopwatch.StartNew();
        var chunks = await _cache.GetActiveAsync(ct);

        var emptyEmbed = chunks.Count(c => c.Embedding.Length == 0);
        var dimMismatch = chunks.Count(c => c.Embedding.Length > 0 && c.Embedding.Length != queryVector.Length);
        _logger.LogInformation(
            "[RAG] Cache chunks={Total} emptyEmbed={Empty} dimMismatch={Mismatch} queryDim={Dim}",
            chunks.Count,
            emptyEmbed,
            dimMismatch,
            queryVector.Length);

        // 1) Tüm chunk'ları skorla — lexical eşleşme sayısı teknik terim sorgularında sırayı belirler
        var ranked = chunks
            .Select(c =>
            {
                var sim = EmbeddingService.CosineSimilarity(queryVector, c.Embedding);
                var lexCount = CountLexicalMatches(c.Content, queryTokens);
                return new RankedChunk(c, sim, lexCount);
            })
            .OrderByDescending(x => x.LexicalMatchCount)
            .ThenByDescending(x => x.Similarity)
            .ToList();

        var candidates = new List<RetrievalCandidate>();
        foreach (var item in ranked)
        {
            var (ok, decision, reason) = Decide(item, queryTokens);
            candidates.Add(new RetrievalCandidate(
                item.Chunk.DocumentName,
                item.Similarity,
                decision,
                reason,
                item.Chunk.ChunkIndex,
                Preview(item.Chunk.Content)));
        }

        // 2) Kabul: Decide → çok terimli sorguda önce tam lexical eşleşme (jumbo+ping)
        var acceptedRanked = ranked
            .Where(x => Decide(x, queryTokens).Ok)
            .OrderByDescending(x => x.LexicalMatchCount)
            .ThenByDescending(x => x.Similarity)
            .ToList();

        if (queryTokens.Count >= 2)
        {
            var fullLexical = acceptedRanked
                .Where(x => x.LexicalMatchCount == queryTokens.Count)
                .ToList();
            if (fullLexical.Count > 0)
                acceptedRanked = fullLexical;
        }

        var topAccepted = acceptedRanked
            .Take(k)
            .Select(x => new SearchResultDto(
                x.Chunk.ChunkId,
                x.Chunk.DocumentId,
                x.Chunk.DocumentName,
                x.Chunk.Content,
                x.Chunk.ChunkIndex,
                x.Similarity))
            .ToList();

        swRet.Stop();

        if (_options.EnablePerformanceLogs)
        {
            _logger.LogInformation("[Embedding] {Ms} ms", swEmbed.ElapsedMilliseconds);
            _logger.LogInformation(
                "[Retrieval] {Ms} ms (accepted={Accepted}/{Total}, minSim={Min}, confident={Conf}, lexical={Lex})",
                swRet.ElapsedMilliseconds,
                topAccepted.Count,
                ranked.Count,
                _options.MinSimilarity,
                _options.ConfidentSimilarity,
                _options.EnableLexicalFilter);
        }

        if (ShouldDebug)
            LogRagDebug(query, queryVector.Length, ranked, candidates, topAccepted, queryTokens);

        var context = BuildContext(topAccepted);
        return new RetrievalOutcome(
            topAccepted,
            candidates,
            topAccepted.Count > 0,
            context,
            queryVector.Length,
            chunks.Count);
    }

    private (bool Ok, string Decision, string Reason) Decide(RankedChunk item, IReadOnlyList<string> queryTokens)
    {
        if (item.Chunk.Embedding.Length == 0)
            return (false, "REJECTED", "empty embedding");

        // Teknik terim eşleşmesi (jumbo, MTU…): cosine düşük olsa bile LexicalMinSimilarity üstünü kabul et
        if (_options.EnableLexicalFilter && item.LexicalMatchCount > 0)
        {
            if (item.Similarity >= _options.LexicalMinSimilarity)
            {
                return (true, "ACCEPTED",
                    $"lexical hit ({item.LexicalMatchCount}/{queryTokens.Count}) @ {item.Similarity:F4}");
            }

            return (false, "REJECTED",
                $"lexical hit but below LexicalMinSimilarity ({item.Similarity:F4} < {_options.LexicalMinSimilarity:F2})");
        }

        if (item.Similarity < _options.MinSimilarity)
        {
            return (false, "REJECTED",
                $"below MinSimilarity ({item.Similarity:F4} < {_options.MinSimilarity:F2})");
        }

        if (!_options.EnableLexicalFilter)
        {
            return (true, "ACCEPTED",
                $"above MinSimilarity (lexical off) ({item.Similarity:F4})");
        }

        if (item.Similarity >= _options.ConfidentSimilarity)
        {
            return (true, "ACCEPTED",
                $"confident similarity ({item.Similarity:F4} >= {_options.ConfidentSimilarity:F2})");
        }

        return (false, "REJECTED",
            $"no lexical overlap ({item.Similarity:F4}; tokens=[{string.Join(", ", queryTokens)}])");
    }

    private bool ShouldDebug =>
        _options.EnableRagDebug || _env.IsDevelopment();

    private void LogRagDebug(
        string query,
        int queryDim,
        IReadOnlyList<RankedChunk> ranked,
        IReadOnlyList<RetrievalCandidate> candidates,
        IReadOnlyList<SearchResultDto> accepted,
        IReadOnlyList<string> queryTokens)
    {
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("[RAG DEBUG]");
        sb.AppendLine($"Query: {query}");
        sb.AppendLine($"EmbeddingModel: {_options.OllamaEmbeddingModel}");
        sb.AppendLine($"QueryEmbeddingDim: {queryDim}");
        sb.AppendLine($"CachedChunks: {ranked.Count}");
        sb.AppendLine($"MinSimilarity: {_options.MinSimilarity}");
        sb.AppendLine($"ConfidentSimilarity: {_options.ConfidentSimilarity}");
        sb.AppendLine($"LexicalMinSimilarity: {_options.LexicalMinSimilarity}");
        sb.AppendLine($"LexicalFilter: {_options.EnableLexicalFilter} tokens=[{string.Join(", ", queryTokens)}]");
        sb.AppendLine();

        var top = candidates.Take(10).ToList();
        for (var i = 0; i < top.Count; i++)
        {
            var c = top[i];
            sb.AppendLine($"{i + 1}. {c.DocumentName}");
            sb.AppendLine($"   Chunk: {c.ChunkIndex} | {c.ChunkPreview}");
            sb.AppendLine($"   Similarity: {c.Similarity:F4}");
            sb.AppendLine($"   {c.Decision}");
            sb.AppendLine($"   Reason: {c.Reason}");
            sb.AppendLine();
        }

        if (accepted.Count == 0)
        {
            sb.AppendLine("Final Context: NONE");
            sb.AppendLine("LLM Request: SKIPPED");
            sb.AppendLine($"Final Answer: {_options.NoContextAnswer}");
        }
        else
        {
            sb.AppendLine($"Final Context: {accepted.Count} chunk(s)");
            foreach (var a in accepted)
                sb.AppendLine($"  - {a.DocumentName} chunk {a.ChunkIndex} @ {a.Similarity:F2}");
            sb.AppendLine("LLM Request: WILL_CALL");
        }

        _logger.LogInformation("{Debug}", sb.ToString());
    }

    private static string BuildContext(IReadOnlyList<SearchResultDto> results)
    {
        if (results.Count == 0)
            return string.Empty;

        // Ham etiket yok — LLM'in "Kaynak 1" / "---" / "CONTEXT" sızdırmasını önlemek için
        // yalnızca chunk metinleri birleştirilir.
        var sb = new StringBuilder();
        foreach (var r in results)
        {
            sb.AppendLine(r.Content.Trim());
            sb.AppendLine();
        }

        return sb.ToString().Trim();
    }

    private static int CountLexicalMatches(string chunkContent, IReadOnlyList<string> queryTokens)
    {
        if (queryTokens.Count == 0)
            return 0;
        var normalizedChunk = Normalize(chunkContent);
        return queryTokens.Count(t => normalizedChunk.Contains(t, StringComparison.Ordinal));
    }

    private static bool HasLexicalHit(string chunkContent, IReadOnlyList<string> queryTokens) =>
        CountLexicalMatches(chunkContent, queryTokens) > 0;

    internal static List<string> ExtractQueryTokens(string query)
    {
        var normalized = Normalize(query);
        return Regex.Split(normalized, @"[^a-z0-9çğıöşü]+")
            .Where(t => t.Length >= 3)
            .Where(t => !Stopwords.Contains(t))
            .Distinct()
            .ToList();
    }

    private static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var lower = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(lower.Length);
        foreach (var ch in lower)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string Preview(string content)
    {
        var flat = content.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length <= 90 ? flat : flat[..90];
    }

    private sealed record RankedChunk(CachedChunk Chunk, double Similarity, int LexicalMatchCount);
}
