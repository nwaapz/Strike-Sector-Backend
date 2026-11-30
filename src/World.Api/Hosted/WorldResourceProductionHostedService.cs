using Microsoft.AspNetCore.SignalR;
using StrikeSector.World.Api.Hubs;
using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Hosted;

public sealed class WorldResourceProductionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WorldResourceProductionHostedService> _logger;
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2);

    public WorldResourceProductionHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<WorldResourceProductionHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("HQ resource production started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var production = scope.ServiceProvider.GetRequiredService<WorldResourceProductionProcessor>();
                var affected = await production.ProcessAsync(DateTimeOffset.UtcNow, stoppingToken);
                if (affected.Count > 0)
                    await PushWalletsAsync(scope.ServiceProvider, affected, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HQ resource production tick failed");
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private static async Task PushWalletsAsync(
        IServiceProvider services,
        IReadOnlyList<string> playFabIds,
        CancellationToken cancellationToken)
    {
        var players = services.GetRequiredService<WorldPlayerService>();
        var hub = services.GetRequiredService<IHubContext<MapHub>>();
        foreach (var playFabId in playFabIds)
        {
            var wallet = await players.ListWalletAsync(playFabId, cancellationToken);
            await hub.Clients.User(playFabId).SendAsync(
                "WorldResources",
                new WorldResourcesDto { Resources = wallet },
                cancellationToken);
        }
    }
}
