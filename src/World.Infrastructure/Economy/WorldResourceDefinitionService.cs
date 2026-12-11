using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Economy;

public sealed class WorldResourceDefinitionService
{
    private readonly WorldDbContext _db;
    private readonly WorldCache _cache;

    public WorldResourceDefinitionService(WorldDbContext db, WorldCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<List<WorldResourceDefinition>> ListAsync(CancellationToken cancellationToken)
    {
        var cached = await _cache.GetJsonAsync<List<WorldResourceDefinition>>(
            WorldCacheKeys.Catalog,
            cancellationToken);
        if (cached is not null)
            return cached;

        var rows = await _db.ResourceDefinitions
            .AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Catalog, rows, cancellationToken);
        return rows;
    }

    public async Task<(bool Ok, string? Error, WorldResourceDefinition? Resource)> AddAsync(
        string? name,
        int initialAmount,
        string iconPath,
        Guid? id,
        CancellationToken cancellationToken)
    {
        if (!WorldResourceDefinition.TryNormalizeName(name, out var display, out var error))
            return (false, error, null);

        if (initialAmount < 0)
            return (false, "Initial amount cannot be negative.", null);

        if (string.IsNullOrWhiteSpace(iconPath))
            return (false, "An icon file is required.", null);

        var taken = await _db.ResourceDefinitions
            .AnyAsync(r => r.Name.ToLower() == display.ToLower(), cancellationToken);
        if (taken)
            return (false, $"A resource named '{display}' already exists.", null);

        var maxOrder = await _db.ResourceDefinitions.MaxAsync(r => (int?)r.SortOrder, cancellationToken) ?? 0;
        var resource = new WorldResourceDefinition
        {
            Id = id is { } guid && guid != Guid.Empty ? guid : Guid.NewGuid(),
            Name = display,
            IconPath = iconPath.Trim(),
            InitialAmount = initialAmount,
            SortOrder = maxOrder + 1,
            ProductionAmountPerTick = 1,
            ProductionMinimumAmountPerTick = 1,
            ProductionMaximumAmountPerTick = 1
        };
        _db.ResourceDefinitions.Add(resource);
        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateCatalogAsync(cancellationToken);
        return (true, null, resource);
    }

    public async Task<(bool Ok, string? Error, string? OldIconPath)> UpdateAsync(
        Guid id,
        string? name,
        int initialAmount,
        string? iconPath,
        CancellationToken cancellationToken)
    {
        if (!WorldResourceDefinition.TryNormalizeName(name, out var display, out var error))
            return (false, error, null);

        if (initialAmount < 0)
            return (false, "Initial amount cannot be negative.", null);

        var resource = await _db.ResourceDefinitions.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (resource is null)
            return (false, "Resource not found.", null);

        var clash = await _db.ResourceDefinitions
            .AnyAsync(r => r.Id != id && r.Name.ToLower() == display.ToLower(), cancellationToken);
        if (clash)
            return (false, $"A resource named '{display}' already exists.", null);

        string? oldIcon = null;
        resource.Name = display;
        resource.InitialAmount = initialAmount;
        if (!string.IsNullOrWhiteSpace(iconPath))
        {
            oldIcon = resource.IconPath;
            resource.IconPath = iconPath.Trim();
        }

        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateCatalogAsync(cancellationToken);
        return (true, null, oldIcon);
    }

    public async Task<(bool Ok, string? Error)> SetPaintDigitAsync(
        Guid id,
        int? paintDigit,
        CancellationToken cancellationToken)
    {
        if (paintDigit is 0)
            paintDigit = null;
        if (paintDigit is int digit && (digit < 1 || digit > 9))
            return (false, "Paint digit must be from 1 to 9.");

        var resource = await _db.ResourceDefinitions.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (resource is null)
            return (false, "Resource not found.");

        if (paintDigit is int value)
        {
            var clash = await _db.ResourceDefinitions
                .AnyAsync(r => r.Id != id && r.PaintDigit == value, cancellationToken);
            if (clash)
                return (false, $"Digit {value} is already assigned.");
        }

        resource.PaintDigit = paintDigit;
        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateCatalogAsync(cancellationToken);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateProductionAsync(
        IReadOnlyList<(Guid Id, int IntervalSeconds, int AmountPerTick, int MinimumAmountPerTick, int MaximumAmountPerTick)> rows,
        CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            if (row.IntervalSeconds < 0)
                return (false, "Seconds per tick cannot be negative.");
            if (row.AmountPerTick < 0)
                return (false, "Amount per tick cannot be negative.");
            if (row.MinimumAmountPerTick < 0 || row.MaximumAmountPerTick < 0)
                return (false, "Bot production amounts cannot be negative.");
            if (row.MinimumAmountPerTick > row.MaximumAmountPerTick)
                return (false, "Bot production minimum cannot exceed maximum.");
        }

        var ids = rows.Select(r => r.Id).Distinct().ToList();
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var defs = await _db.ResourceDefinitions
            .Where(r => ids.Contains(r.Id))
            .ToListAsync(cancellationToken);
        if (defs.Count != ids.Count)
            return (false, "Resource not found.");

        var byId = defs.ToDictionary(d => d.Id);
        var now = DateTimeOffset.UtcNow;
        // Settle elapsed ticks at the old rate before changing any global intervals.
        var affected = await WorldResourceProductionProcessor.CreditDueAsync(_db, now, cancellationToken);
        foreach (var row in rows)
        {
            var def = byId[row.Id];
            if (def.ProductionIntervalSeconds != row.IntervalSeconds)
            {
                // Start a fresh interval; disabled time must never become backdated income.
                await _db.SettlementProduction.Where(p => p.ResourceDefinitionId == row.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.CreditedThrough, now), cancellationToken);
            }
            def.ProductionIntervalSeconds = row.IntervalSeconds;
            def.ProductionAmountPerTick = row.AmountPerTick;
            def.ProductionMinimumAmountPerTick = row.MinimumAmountPerTick;
            def.ProductionMaximumAmountPerTick = row.MaximumAmountPerTick;
            if (row.IntervalSeconds == 0)
                def.LastProductionAt = null;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveManyAsync(affected.Select(WorldCacheKeys.Wallet), cancellationToken);
        await InvalidateCatalogAsync(cancellationToken);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error, string? IconPath)> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var resource = await _db.ResourceDefinitions.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (resource is null)
            return (false, "Resource not found.", null);

        var iconPath = resource.IconPath;
        _db.ResourceDefinitions.Remove(resource);
        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateCatalogAsync(cancellationToken);
        await _cache.RemoveByPrefixAsync("wallet:", cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Fields, cancellationToken);
        return (true, null, iconPath);
    }

    private Task InvalidateCatalogAsync(CancellationToken cancellationToken) =>
        _cache.RemoveAsync(WorldCacheKeys.Catalog, cancellationToken);
}
