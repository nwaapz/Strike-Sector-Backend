using StrikeSector.World.Domain.Simulation;

namespace StrikeSector.World.Worker;

public sealed class WorldTickWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WorldTickWorker> _logger;
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2);

    public WorldTickWorker(IServiceScopeFactory scopeFactory, ILogger<WorldTickWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("World tick worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var now = DateTimeOffset.UtcNow;
                var events = scope.ServiceProvider.GetRequiredService<IDueEventProcessor>();
                var processed = await events.ProcessDueAsync(now, stoppingToken);
                if (processed > 0)
                    _logger.LogInformation("Processed {Count} due events", processed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tick failed");
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }
}
