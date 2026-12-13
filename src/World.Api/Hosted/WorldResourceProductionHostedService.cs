using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Persistence;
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
                await CompleteBuildOrdersAsync(scope.ServiceProvider, stoppingToken);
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

    private static async Task CompleteBuildOrdersAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<WorldDbContext>();
        var now = DateTimeOffset.UtcNow;
        if (!await db.UnitBuildOrders.AnyAsync(o => o.DueAt <= now, ct)) return;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var orders = await db.UnitBuildOrders.Where(o => o.DueAt <= now).OrderBy(o => o.DueAt).ToListAsync(ct);
        var updates = new List<(string Player, string Unit, long Ready, string[] CompletedIds, object[] Partial)>();
        foreach (var group in orders.GroupBy(o => new { o.PlayFabId, o.UnitId }))
        {
            var reserve = await db.PlayerUnits.SingleAsync(u => u.PlayFabId == group.Key.PlayFabId && u.UnitId == group.Key.UnitId, ct);
            var partial = new List<object>();
            foreach (var order in group)
            {
                var due = order.DueAt!.Value;
                int produced = order.SecondsPerUnit == 0 ? order.Remaining :
                    (int)Math.Min(order.Remaining, 1 + Math.Floor((now - due).TotalSeconds / order.SecondsPerUnit));
                reserve.Amount = checked(reserve.Amount + produced);
                order.Remaining -= produced;
                order.ReadyAmount = reserve.Amount;
                order.DueAt = order.Remaining == 0 ? null : due.AddSeconds((long)produced * order.SecondsPerUnit);
                if (order.DueAt is { } next)
                    partial.Add(new { orderId = order.OrderId, quantity = order.Remaining,
                        durationSeconds = order.SecondsPerUnit, remainingSeconds = (next - now).TotalSeconds });
            }
            updates.Add((reserve.PlayFabId, reserve.UnitId, reserve.Amount, group.Where(o => o.Remaining == 0).Select(o => o.OrderId).ToArray(), partial.ToArray()));
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var hub = services.GetRequiredService<IHubContext<MapHub>>();
        foreach (var update in updates)
            await hub.Clients.User(update.Player).SendAsync("UnitBuildCompleted",
                new { unitId = update.Unit, readyAmount = update.Ready, completedOrderIds = update.CompletedIds, activeOrders = update.Partial }, ct);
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
