using DatacenterRag.Api.Data;
using DatacenterRag.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DatacenterRag.Api.Repositories;

public class ChunkRepository
{
    private readonly AppDbContext _db;

    public ChunkRepository(AppDbContext db) => _db = db;

    public async Task AddRangeAsync(IEnumerable<DocumentChunk> chunks, CancellationToken ct = default)
    {
        _db.Chunks.AddRange(chunks);
        await _db.SaveChangesAsync(ct);
    }

    public Task DeleteByDocumentIdAsync(Guid documentId, CancellationToken ct = default) =>
        _db.Chunks.Where(c => c.DocumentId == documentId).ExecuteDeleteAsync(ct);

    /// <summary>
    /// Aktif dokümanların chunk'larını document adı ile birlikte getirir (retrieval için).
    /// </summary>
    public Task<List<DocumentChunk>> GetActiveChunksWithDocumentsAsync(CancellationToken ct = default) =>
        _db.Chunks
            .AsNoTracking()
            .Include(c => c.Document)
            .Where(c => c.Document != null && c.Document.IsActive)
            .ToListAsync(ct);

    public Task<List<DocumentChunk>> GetByDocumentIdAsync(Guid documentId, CancellationToken ct = default) =>
        _db.Chunks
            .AsNoTracking()
            .Where(c => c.DocumentId == documentId)
            .OrderBy(c => c.ChunkIndex)
            .ToListAsync(ct);
}
