using System.Text.Json;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Embedding oluşturma ve serileştirme. OllamaService üzerine ince bir katman.
/// </summary>
public class EmbeddingService
{
    private readonly OllamaService _ollama;

    public EmbeddingService(OllamaService ollama) => _ollama = ollama;

    public Task<float[]> EmbedAsync(string text, CancellationToken ct = default) =>
        _ollama.CreateEmbeddingAsync(text, ct);

    public static string Serialize(float[] vector) =>
        JsonSerializer.Serialize(vector);

    public static float[] Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
            return [];

        return JsonSerializer.Deserialize<float[]>(json) ?? [];
    }

    /// <summary>Cosine similarity: 1 = aynı yön, 0 = dik, -1 = zıt.</summary>
    public static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length == 0 || b.Length == 0 || a.Length != b.Length)
            return 0;

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom < 1e-12 ? 0 : dot / denom;
    }
}
