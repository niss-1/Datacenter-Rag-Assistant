using DatacenterRag.Api.Repositories;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Aktif chunk embedding'lerini bellekte tutar — küçük/orta koleksiyonlarda hızlı cosine search.
/// Singleton: IServiceScopeFactory ile scoped repository kullanır.
/// </summary>
public class EmbeddingCacheService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmbeddingCacheService> _logger;
    private readonly object _lock = new();
    private List<CachedChunk>? _cache;

    public EmbeddingCacheService(IServiceScopeFactory scopeFactory, ILogger<EmbeddingCacheService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public void Invalidate()
    {
        lock (_lock)
            _cache = null;
    }

    public async Task<IReadOnlyList<CachedChunk>> GetActiveAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_cache is not null)
                return _cache;
        }

        using var scope = _scopeFactory.CreateScope();
        var chunks = scope.ServiceProvider.GetRequiredService<ChunkRepository>();
        var entities = await chunks.GetActiveChunksWithDocumentsAsync(ct);

        var loaded = entities
            .Select(c => new CachedChunk(
                c.Id,
                c.DocumentId,
                // Kullanıcıya kaynak olarak dosya adını göster (örn. kilavuz.pdf)
                !string.IsNullOrWhiteSpace(c.Document?.FileName)
                    ? c.Document!.FileName
                    : (c.Document?.Name ?? "unknown"),
                c.ChunkIndex,
                c.Content,
                EmbeddingService.Deserialize(c.Embedding)))
            .Where(c => c.Embedding.Length > 0)
            .ToList();

        lock (_lock)
        {
            _cache = loaded;
            _logger.LogInformation(
                "Embedding cache yüklendi: {Count} chunk, dims={Dims}",
                loaded.Count,
                string.Join(",", loaded.Select(c => c.Embedding.Length).Distinct()));
            return _cache;
        }
    }
}

public record CachedChunk(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    int ChunkIndex,
    string Content,
    float[] Embedding);
