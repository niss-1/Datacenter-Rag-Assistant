namespace DatacenterRag.Api.Models;

public class DocumentChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int ChunkIndex { get; set; }
    public string Content { get; set; } = string.Empty;

    /// <summary>Embedding vektörü JSON dizi olarak saklanır (örn. [0.1, -0.2, ...]).</summary>
    public string Embedding { get; set; } = "[]";

    public string Metadata { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Document? Document { get; set; }
}
