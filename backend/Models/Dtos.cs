namespace DatacenterRag.Api.Models;

public record ChatRequest(string Question);

public record SearchRequest(string Query, int? TopK = null);

public record DocumentDto(
    Guid Id,
    string Name,
    string FileName,
    string FileType,
    bool IsActive,
    int ChunkCount,
    DateTime CreatedAt);

public record SearchResultDto(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    string Content,
    int ChunkIndex,
    double Similarity);

public record SearchResponse(
    IReadOnlyList<SearchResultDto> Results,
    bool HasRelevantContext,
    IReadOnlyList<RetrievalCandidate>? DebugCandidates = null);

public record OllamaStatusDto(
    bool Connected,
    string Model,
    string EmbeddingModel,
    bool ModelAvailable,
    bool EmbeddingModelAvailable,
    string Message);

public record HealthDto(string Status, DateTime Timestamp, string Version);

public record UploadProgressDto(string Stage, string Message);

public record ApiError(string Message);
