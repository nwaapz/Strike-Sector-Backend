using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Domain.Team;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldPlayerService
{
    private readonly WorldDbContext _db;
    private readonly IPlayFabTokenValidator _playFab;
    private readonly WorldCache _cache;

    public WorldPlayerService(
        WorldDbContext db,
        IPlayFabTokenValidator playFab,
        WorldCache cache)
    {
        _db = db;
        _playFab = playFab;
        _cache = cache;
    }

    public async Task<(WorldPlayer Player, bool IsNew)> GetOrAssignAsync(
        string playFabId,
        string? displayName,
        CancellationToken cancellationToken,
        Guid? selectedCityId = null)
    {
        var name = NormalizeDisplayName(displayName);
        if (name.Length == 0)
            name = NormalizeDisplayName(await _playFab.GetTitleDisplayNameAsync(playFabId, cancellationToken));

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await StrikeSector.World.Infrastructure.Economy.WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var player = await _db.Players.FindAsync([playFabId], cancellationToken);
        var isNew = player is null;
        if (player is null)
        {
            if (!selectedCityId.HasValue || selectedCityId.Value == Guid.Empty)
                throw new InvalidOperationException("Choose an available starting city before entering the world.");

            var settlement = await _db.Settlements
                .SingleOrDefaultAsync(s => s.Id == selectedCityId.Value, cancellationToken)
                ?? throw new InvalidOperationException("The selected starting city no longer exists.");
            if (settlement.OwnerPlayFabId is not null
                || await _db.Players.AnyAsync(p => p.X == settlement.X && p.Y == settlement.Y, cancellationToken))
                throw new InvalidOperationException("That city is no longer available. Choose another starting city.");

            var now = DateTimeOffset.UtcNow;
            player = new WorldPlayer { PlayFabId = playFabId, DisplayName = name,
                X = settlement.X, Y = settlement.Y, AssignedAt = now };
            _db.Players.Add(player);
            settlement.OwnerPlayFabId = playFabId;
            settlement.ProductionStartedAt = now;
            await InitializeNewPlayerProductionAsync(_db, settlement.Id, now, cancellationToken);
        }
        else if (name.Length > 0)
        {
            player.DisplayName = name;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await EnsureWalletAsync(playFabId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Wallet(playFabId), cancellationToken);
        return (player, isNew);
    }

    public async Task<IReadOnlyList<WorldStartingCityDto>> ListAvailableStartingCitiesAsync(
        CancellationToken cancellationToken, int offset = 0, int limit = 100)
    {
        return await _db.Settlements.AsNoTracking()
            .Where(s => s.OwnerPlayFabId == null
                && !_db.Players.Any(p => p.X == s.X && p.Y == s.Y))
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id)
            .Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, 100))
            .Select(s => new WorldStartingCityDto(s.Id, s.Name, s.X, s.Y))
            .ToListAsync(cancellationToken);
    }

    // Called only for a newly created player, inside the locked assignment transaction.
    // Reusing a previously owned city must not inherit its old owner's production upgrades.
    internal static Task<int> InitializeNewPlayerProductionAsync(WorldDbContext db, Guid settlementId,
        DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SettlementProduction"
                ("SettlementId", "ResourceDefinitionId", "AmountPerTick", "IntervalSeconds", "CreditedThrough")
            SELECT {settlementId}, r."Id", r."ProductionAmountPerTick",
                   GREATEST(1, r."ProductionIntervalSeconds"), {now}
            FROM "ResourceDefinitions" r
            ON CONFLICT ("SettlementId", "ResourceDefinitionId") DO UPDATE
            SET "AmountPerTick" = EXCLUDED."AmountPerTick",
                "IntervalSeconds" = EXCLUDED."IntervalSeconds",
                "CreditedThrough" = EXCLUDED."CreditedThrough"
            """, cancellationToken);

    public async Task<List<WorldPlayerResourceDto>> ListWalletAsync(
        string playFabId,
        CancellationToken cancellationToken)
    {
        var key = WorldCacheKeys.Wallet(playFabId);
        var cached = await _cache.GetJsonAsync<List<WorldPlayerResourceDto>>(key, cancellationToken);
        if (cached is not null)
            return cached;

        var wallet = await _db.PlayerResources
            .Where(r => r.PlayFabId == playFabId)
            .Join(
                _db.ResourceDefinitions,
                row => row.ResourceDefinitionId,
                def => def.Id,
                (row, def) => new { row.Amount, def.Id, def.Name, def.SortOrder })
            .GroupJoin(
                from settlement in _db.Settlements
                where settlement.OwnerPlayFabId == playFabId
                from production in settlement.Production
                select production,
                walletRow => walletRow.Id,
                production => production.ResourceDefinitionId,
                (walletRow, productionRows) => new { walletRow, productionRows })
            .OrderBy(x => x.walletRow.SortOrder)
            .ThenBy(x => x.walletRow.Name)
            .SelectMany(x => x.productionRows.DefaultIfEmpty(),
                (x, production) => new WorldPlayerResourceDto(
                    x.walletRow.Name, x.walletRow.Amount, production == null ? 0 : production.AmountPerTick))
            .ToListAsync(cancellationToken);
        await _cache.SetJsonAsync(key, wallet, cancellationToken);
        return wallet;
    }

    private async Task EnsureWalletAsync(string playFabId, CancellationToken cancellationToken)
    {
        var catalog = await _db.ResourceDefinitions
            .AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);
        if (catalog.Count == 0)
            return;

        var existingDefinitionIds = await _db.PlayerResources
            .Where(r => r.PlayFabId == playFabId)
            .Select(r => r.ResourceDefinitionId)
            .ToHashSetAsync(cancellationToken);

        foreach (var def in catalog.Where(def => !existingDefinitionIds.Contains(def.Id)))
        {
            _db.PlayerResources.Add(new WorldPlayerResource
            {
                PlayFabId = playFabId,
                ResourceDefinitionId = def.Id,
                Amount = def.InitialAmount
            });
        }

        if (!catalog.Any(def => !existingDefinitionIds.Contains(def.Id)))
            return;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WorldPlayer>> ListAsync(CancellationToken cancellationToken)
    {
        var players = await _db.Players
            .OrderByDescending(p => p.AssignedAt)
            .ToListAsync(cancellationToken);

        var missing = players.Where(p => string.IsNullOrWhiteSpace(p.DisplayName)).ToList();
        var changed = false;
        foreach (var player in missing)
        {
            var name = await _playFab.GetTitleDisplayNameAsync(player.PlayFabId, cancellationToken);
            if (string.IsNullOrWhiteSpace(name))
                continue;

            player.DisplayName = NormalizeDisplayName(name);
            changed = true;
        }

        if (changed)
            await _db.SaveChangesAsync(cancellationToken);

        return players;
    }

    public async Task<bool> DeleteAsync(string playFabId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(playFabId))
            return false;

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await StrikeSector.World.Infrastructure.Economy.WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var player = await _db.Players.FirstOrDefaultAsync(p => p.PlayFabId == playFabId, cancellationToken);
        if (player is null)
            return false;

        var stations = await _db.Stations
            .Where(s => s.PlayerId == playFabId)
            .ToListAsync(cancellationToken);
        foreach (var station in stations)
        {
            station.PlayerId = null;
            station.OwnerTeam = ClanType.None;
        }

        _db.Players.Remove(player);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Wallet(playFabId), cancellationToken);
        return true;
    }

    private static string NormalizeDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return string.Empty;

        var name = displayName.Trim();
        return name.Length <= 32 ? name : name[..32];
    }
}
