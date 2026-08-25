namespace DatacenterRag.Api.Configuration;

/// <summary>
/// RAG ve Ollama ayarları. appsettings.json veya environment variable ile değiştirilebilir.
/// </summary>
public class RagOptions
{
    public const string SectionName = "Rag";

    public string OllamaBaseUrl { get; set; } = "http://localhost:11434";
    public string OllamaModel { get; set; } = "qwen2.5:3b";
    public string OllamaEmbeddingModel { get; set; } = "nomic-embed-text";
    public int TopK { get; set; } = 4;
    public int ChunkSize { get; set; } = 550;
    public int ChunkOverlap { get; set; } = 80;
    public int MaxOutputTokens { get; set; } = 350;

    /// <summary>
    /// Mutlak taban eşik. Bunun altındaki chunk'lar elenir (lexical bypass hariç).
    /// nomic-embed-text için 0.65–0.70 bandı pratikte dengeli.
    /// </summary>
    public double MinSimilarity { get; set; } = 0.65;

    /// <summary>
    /// Lexical eşleşme yoksa bu eşiğin üstü yine de kabul edilir.
    /// 0.70: ~0.77 gibi teknik eşleşmeler lexical olmasa da context'e girer.
    /// </summary>
    public double ConfidentSimilarity { get; set; } = 0.70;

    /// <summary>
    /// Sorgu terimi chunk içinde geçiyorsa MinSimilarity altına inilebilir (taban).
    /// "jumbo ping" gibi kısa teknik sorgularda cosine düşük kalabilir (~0.50).
    /// </summary>
    public double LexicalMinSimilarity { get; set; } = 0.40;

    /// <summary>
    /// Min–Confident bandında sorgu kelimelerinin chunk içinde geçmesini zorunlu kılar.
    /// </summary>
    public bool EnableLexicalFilter { get; set; } = true;

    public string NoContextAnswer { get; set; } = "Bu bilgi yüklenen dokümanlarda bulunamadı.";
    public string KeepAlive { get; set; } = "30m";
    public long MaxUploadBytes { get; set; } = 20 * 1024 * 1024;
    public string DocumentsPath { get; set; } = "";
    public string DatabasePath { get; set; } = "";
    public bool EnablePerformanceLogs { get; set; } = true;

    /// <summary>Development'ta RAG retrieval debug loglarını yaz.</summary>
    public bool EnableRagDebug { get; set; } = true;
}
