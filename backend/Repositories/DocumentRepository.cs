using DatacenterRag.Api.Data;
using DatacenterRag.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DatacenterRag.Api.Repositories;

public class DocumentRepository
{
    private readonly AppDbContext _db;

    public DocumentRepository(AppDbContext db) => _db = db;

    public Task<List<Document>> GetAllAsync(CancellationToken ct = default) =>
        _db.Documents
            .AsNoTracking()
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

    public Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Documents.FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<Document?> GetByHashAsync(string hash, CancellationToken ct = default) =>
        _db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.FileHash == hash, ct);

    public Task<int> GetChunkCountAsync(Guid documentId, CancellationToken ct = default) =>
        _db.Chunks.CountAsync(c => c.DocumentId == documentId, ct);

    public async Task AddAsync(Document document, CancellationToken ct = default)
    {
        _db.Documents.Add(document);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Document document, CancellationToken ct = default)
    {
        _db.Documents.Update(document);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Document document, CancellationToken ct = default)
    {
        _db.Documents.Remove(document);
        await _db.SaveChangesAsync(ct);
    }
}
