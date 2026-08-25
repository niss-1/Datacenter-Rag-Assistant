using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Data;
using DatacenterRag.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Controllers;

/// <summary>RAG / embedding tanı bilgisi (development).</summary>
[ApiController]
[Route("api/debug")]
public class DebugController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly EmbeddingCacheService _cache;
    private readonly EmbeddingService _embedding;
    private readonly RagOptions _options;

    public DebugController(
        AppDbContext db,
        EmbeddingCacheService cache,
        EmbeddingService embedding,
        IOptions<RagOptions> options)
    {
        _db = db;
        _cache = cache;
        _embedding = embedding;
        _options = options.Value;
    }

    [HttpGet("rag")]
    public async Task<IActionResult> Rag(CancellationToken ct)
    {
        var totalChunks = await _db.Chunks.CountAsync(ct);
        var rows = await _db.Chunks.AsNoTracking()
            .Select(c => c.Embedding)
            .ToListAsync(ct);

        var valid = 0;
        var empty = 0;
        var dims = new Dictionary<int, int>();
        foreach (var json in rows)
        {
            var vec = EmbeddingService.Deserialize(json);
            if (vec.Length == 0)
            {
                empty++;
                continue;
            }

            valid++;
            dims[vec.Length] = dims.GetValueOrDefault(vec.Length) + 1;
        }

        var cached = await _cache.GetActiveAsync(ct);

        double? selfSim = null;
        int? storedDim = null;
        int? liveDim = null;
        string? selfCheck = null;
        var sample = cached.FirstOrDefault(c => c.Embedding.Length > 0);
        if (sample is not null)
        {
            storedDim = sample.Embedding.Length;
            try
            {
                var live = await _embedding.EmbedAsync(sample.Content, ct);
                liveDim = live.Length;
                selfSim = EmbeddingService.CosineSimilarity(live, sample.Embedding);
                selfCheck = selfSim >= 0.95
                    ? "OK — stored embedding matches current model"
                    : "WARN — stored embedding may be from a different model; POST /api/reindex";
            }
            catch (Exception ex)
            {
                selfCheck = "embedding probe failed: " + ex.Message;
            }
        }

        return Ok(new
        {
            embeddingModel = _options.OllamaEmbeddingModel,
            llmModel = _options.OllamaModel,
            minSimilarity = _options.MinSimilarity,
            confidentSimilarity = _options.ConfidentSimilarity,
            enableLexicalFilter = _options.EnableLexicalFilter,
            topK = _options.TopK,
            sqliteChunkCount = totalChunks,
            validEmbeddingCount = valid,
            emptyEmbeddingCount = empty,
            embeddingDimensions = dims,
            cachedChunkCount = cached.Count,
            sampleStoredDim = storedDim,
            sampleLiveDim = liveDim,
            sampleSelfCosine = selfSim,
            selfCheck
        });
    }
}
