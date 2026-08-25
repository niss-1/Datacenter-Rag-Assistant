using DatacenterRag.Api.Configuration;
using DatacenterRag.Api.Data;
using DatacenterRag.Api.Repositories;
using DatacenterRag.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Environment variable override desteği (OLLAMA_BASE_URL vb.)
builder.Configuration.AddEnvironmentVariables();

builder.Services.Configure<RagOptions>(options =>
{
    builder.Configuration.GetSection(RagOptions.SectionName).Bind(options);

    // Ortam değişkenleri section'ı ezer
    options.OllamaBaseUrl = Environment.GetEnvironmentVariable("OLLAMA_BASE_URL") ?? options.OllamaBaseUrl;
    options.OllamaModel = Environment.GetEnvironmentVariable("OLLAMA_MODEL") ?? options.OllamaModel;
    options.OllamaEmbeddingModel = Environment.GetEnvironmentVariable("OLLAMA_EMBEDDING_MODEL") ?? options.OllamaEmbeddingModel;

    if (int.TryParse(Environment.GetEnvironmentVariable("TOP_K"), out var topK))
        options.TopK = topK;
    if (int.TryParse(Environment.GetEnvironmentVariable("CHUNK_SIZE"), out var chunkSize))
        options.ChunkSize = chunkSize;
    if (int.TryParse(Environment.GetEnvironmentVariable("CHUNK_OVERLAP"), out var overlap))
        options.ChunkOverlap = overlap;
    if (int.TryParse(Environment.GetEnvironmentVariable("MAX_OUTPUT_TOKENS"), out var maxTokens))
        options.MaxOutputTokens = maxTokens;
    if (double.TryParse(Environment.GetEnvironmentVariable("MIN_SIMILARITY"),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var minSim))
        options.MinSimilarity = minSim;
    if (double.TryParse(Environment.GetEnvironmentVariable("CONFIDENT_SIMILARITY"),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var confSim))
        options.ConfidentSimilarity = confSim;
    if (double.TryParse(Environment.GetEnvironmentVariable("LEXICAL_MIN_SIMILARITY"),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var lexMin))
        options.LexicalMinSimilarity = lexMin;
    if (bool.TryParse(Environment.GetEnvironmentVariable("ENABLE_LEXICAL_FILTER"), out var lex))
        options.EnableLexicalFilter = lex;
    if (bool.TryParse(Environment.GetEnvironmentVariable("ENABLE_PERFORMANCE_LOGS"), out var perf))
        options.EnablePerformanceLogs = perf;
    if (bool.TryParse(Environment.GetEnvironmentVariable("ENABLE_RAG_DEBUG"), out var ragDebug))
        options.EnableRagDebug = ragDebug;

    // Proje köküne göre data yolları
    var projectRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, ".."));
    if (string.IsNullOrWhiteSpace(options.DocumentsPath))
        options.DocumentsPath = Path.Combine(projectRoot, "data", "documents");
    if (string.IsNullOrWhiteSpace(options.DatabasePath))
        options.DatabasePath = Path.Combine(projectRoot, "data", "rag.db");

    Directory.CreateDirectory(options.DocumentsPath);
    Directory.CreateDirectory(Path.GetDirectoryName(options.DatabasePath)!);
});

var ragForDb = new RagOptions();
builder.Configuration.GetSection(RagOptions.SectionName).Bind(ragForDb);
var projectRootForDb = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, ".."));
var dbPath = string.IsNullOrWhiteSpace(ragForDb.DatabasePath)
    ? Path.Combine(projectRootForDb, "data", "rag.db")
    : ragForDb.DatabasePath;
Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddHttpClient<OllamaService>();
builder.Services.AddSingleton<EmbeddingCacheService>();
builder.Services.AddScoped<DocumentRepository>();
builder.Services.AddScoped<ChunkRepository>();
builder.Services.AddScoped<DocumentTextExtractor>();
builder.Services.AddScoped<ChunkingService>();
builder.Services.AddScoped<EmbeddingService>();
builder.Services.AddScoped<DocumentService>();
builder.Services.AddScoped<RetrievalService>();
builder.Services.AddScoped<RagChatService>();
builder.Services.AddHostedService<StartupWarmupService>();

builder.Services.AddControllers();
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(p =>
        p.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors();
app.MapControllers();

app.Run();
