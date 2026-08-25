using System.Security.Cryptography;
using System.Text.Json;
using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Models;
using DatacenterRag.Api.Repositories;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Doküman yükleme, silme, aktif/pasif ve reindex işlemleri.
/// </summary>
public class DocumentService
{
    private static readonly HashSet<string> AllowedExtensions = [".pdf", ".docx", ".txt"];

    private readonly DocumentRepository _documents;
    private readonly ChunkRepository _chunks;
    private readonly DocumentTextExtractor _extractor;
    private readonly ChunkingService _chunking;
    private readonly EmbeddingService _embedding;
    private readonly EmbeddingCacheService _cache;
    private readonly RagOptions _options;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(
        DocumentRepository documents,
        ChunkRepository chunks,
        DocumentTextExtractor extractor,
        ChunkingService chunking,
        EmbeddingService embedding,
        EmbeddingCacheService cache,
        IOptions<RagOptions> options,
        ILogger<DocumentService> logger)
    {
        _documents = documents;
        _chunks = chunks;
        _extractor = extractor;
        _chunking = chunking;
        _embedding = embedding;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<List<DocumentDto>> ListAsync(CancellationToken ct = default)
    {
        var docs = await _documents.GetAllAsync(ct);
        var result = new List<DocumentDto>();
        foreach (var d in docs)
        {
            var count = await _documents.GetChunkCountAsync(d.Id, ct);
            result.Add(new DocumentDto(d.Id, d.Name, d.FileName, d.FileType, d.IsActive, count, d.CreatedAt));
        }

        return result;
    }

    public async Task<(DocumentDto? Doc, string? Error, bool Duplicate)> UploadAsync(
        IFormFile file,
        CancellationToken ct = default)
    {
        if (file.Length == 0)
            return (null, "Boş dosya yüklenemez.", false);

        if (file.Length > _options.MaxUploadBytes)
            return (null, $"Dosya boyutu {_options.MaxUploadBytes / (1024 * 1024)} MB sınırını aşıyor.", false);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return (null, "Sadece PDF, DOCX ve TXT dosyaları desteklenir.", false);

        // Güvenli dosya adı — path traversal engelle
        var safeName = Path.GetFileName(file.FileName);
        safeName = string.Concat(safeName.Split(Path.GetInvalidFileNameChars()));
        if (string.IsNullOrWhiteSpace(safeName))
            return (null, "Geçersiz dosya adı.", false);

        Directory.CreateDirectory(_options.DocumentsPath);

        var tempPath = Path.Combine(_options.DocumentsPath, $"tmp_{Guid.NewGuid():N}{ext}");
        await using (var fs = File.Create(tempPath))
        {
            await file.CopyToAsync(fs, ct);
        }

        string hash;
        await using (var fs = File.OpenRead(tempPath))
        {
            hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
        }

        var existing = await _documents.GetByHashAsync(hash, ct);
        if (existing is not null)
        {
            File.Delete(tempPath);
            return (null, $"Bu dosya zaten yüklü: {existing.Name}", true);
        }

        var storedName = $"{Guid.NewGuid():N}_{safeName}";
        var finalPath = Path.Combine(_options.DocumentsPath, storedName);
        File.Move(tempPath, finalPath);

        try
        {
            _logger.LogInformation("Doküman işleniyor: {Name}", safeName);
            var text = _extractor.Extract(finalPath, ext);
            if (string.IsNullOrWhiteSpace(text))
            {
                File.Delete(finalPath);
                return (null, "Bu doküman işlenemedi. Metin çıkarılamadı.", false);
            }

            var chunkTexts = _chunking.ChunkText(text);
            if (chunkTexts.Count == 0)
            {
                File.Delete(finalPath);
                return (null, "Bu doküman işlenemedi. Chunk oluşturulamadı.", false);
            }

            _logger.LogInformation("Embedding oluşturuluyor: {Count} chunk", chunkTexts.Count);

            var document = new Document
            {
                Name = Path.GetFileNameWithoutExtension(safeName),
                FileName = safeName,
                FileType = ext,
                FileHash = hash,
                FilePath = finalPath,
                IsActive = true
            };

            var chunkEntities = new List<DocumentChunk>();
            for (var i = 0; i < chunkTexts.Count; i++)
            {
                float[] vector;
                try
                {
                    vector = await _embedding.EmbedAsync(chunkTexts[i], ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Embedding hatası");
                    File.Delete(finalPath);
                    return (null, "Embedding oluşturulurken bir hata oluştu.", false);
                }

                chunkEntities.Add(new DocumentChunk
                {
                    DocumentId = document.Id,
                    ChunkIndex = i,
                    Content = chunkTexts[i],
                    Embedding = EmbeddingService.Serialize(vector),
                    Metadata = JsonSerializer.Serialize(new
                    {
                        source = safeName,
                        index = i,
                        embeddingModel = _options.OllamaEmbeddingModel
                    })
                });
            }

            document.Chunks = chunkEntities;
            await _documents.AddAsync(document, ct);
            _cache.Invalidate();

            _logger.LogInformation("Indexleniyor tamamlandı: {Name}, {Count} chunk", safeName, chunkEntities.Count);

            return (new DocumentDto(
                document.Id,
                document.Name,
                document.FileName,
                document.FileType,
                document.IsActive,
                chunkEntities.Count,
                document.CreatedAt), null, false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Doküman işleme hatası");
            if (File.Exists(finalPath))
                File.Delete(finalPath);
            return (null, "Bu doküman işlenemedi.", false);
        }
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _documents.GetByIdAsync(id, ct);
        if (doc is null)
            return (false, "Doküman bulunamadı.");

        if (File.Exists(doc.FilePath))
            File.Delete(doc.FilePath);

        await _documents.DeleteAsync(doc, ct);
        _cache.Invalidate();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> SetActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        var doc = await _documents.GetByIdAsync(id, ct);
        if (doc is null)
            return (false, "Doküman bulunamadı.");

        doc.IsActive = active;
        await _documents.UpdateAsync(doc, ct);
        _cache.Invalidate();
        return (true, null);
    }

    public async Task<(int Documents, int Chunks, string? Error)> ReindexAsync(CancellationToken ct = default)
    {
        var docs = await _documents.GetAllAsync(ct);
        var totalChunks = 0;

        foreach (var summary in docs)
        {
            var doc = await _documents.GetByIdAsync(summary.Id, ct);
            if (doc is null || !File.Exists(doc.FilePath))
                continue;

            await _chunks.DeleteByDocumentIdAsync(doc.Id, ct);

            string text;
            try
            {
                text = _extractor.Extract(doc.FilePath, doc.FileType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reindex extract hatası: {Id}", doc.Id);
                continue;
            }

            var chunkTexts = _chunking.ChunkText(text);
            var entities = new List<DocumentChunk>();
            for (var i = 0; i < chunkTexts.Count; i++)
            {
                var vector = await _embedding.EmbedAsync(chunkTexts[i], ct);
                entities.Add(new DocumentChunk
                {
                    DocumentId = doc.Id,
                    ChunkIndex = i,
                    Content = chunkTexts[i],
                    Embedding = EmbeddingService.Serialize(vector),
                    Metadata = JsonSerializer.Serialize(new
                    {
                        source = doc.FileName,
                        index = i,
                        embeddingModel = _options.OllamaEmbeddingModel
                    })
                });
            }

            await _chunks.AddRangeAsync(entities, ct);
            totalChunks += entities.Count;
        }

        _cache.Invalidate();
        return (docs.Count, totalChunks, null);
    }
}
