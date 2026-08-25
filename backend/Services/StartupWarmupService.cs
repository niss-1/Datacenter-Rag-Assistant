using DatacenterRag.Api.Services;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Uygulama açılışında DB oluşturur ve Ollama modellerini ısıtır.
/// </summary>
public class StartupWarmupService : IHostedService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<StartupWarmupService> _logger;

    public StartupWarmupService(IServiceProvider sp, ILogger<StartupWarmupService> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
        await db.Database.EnsureCreatedAsync(cancellationToken);

        var cache = scope.ServiceProvider.GetRequiredService<EmbeddingCacheService>();
        try
        {
            await cache.GetActiveAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Embedding cache ön yükleme atlandı");
        }

        var ollama = scope.ServiceProvider.GetRequiredService<OllamaService>();
        await ollama.WarmUpAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
