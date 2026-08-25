using DatacenterRag.Api.Models;

namespace DatacenterRag.Api.Models;

/// <summary>Retrieval kararı: kabul edilen kaynaklar + debug bilgisi.</summary>
public record RetrievalOutcome(
    IReadOnlyList<SearchResultDto> Accepted,
    IReadOnlyList<RetrievalCandidate> Candidates,
    bool HasRelevantContext,
    string Context,
    int QueryEmbeddingDimension,
    int CachedChunkCount);

public record RetrievalCandidate(
    string DocumentName,
    double Similarity,
    string Decision,
    string Reason,
    int ChunkIndex,
    string ChunkPreview);
