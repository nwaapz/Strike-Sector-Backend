using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldMapCatalogService
{
    private readonly WorldDbContext _db;
    private readonly WorldBoundsService _bounds;
    private readonly WorldCache _cache;

    public WorldMapCatalogService(WorldDbContext db, WorldBoundsService bounds, WorldCache cache)
    {
        _db = db;
        _bounds = bounds;
        _cache = cache;
    }

    public Task<List<WorldMap>> ListAsync(CancellationToken cancellationToken) =>
        _db.WorldMaps
            .AsNoTracking()
            .OrderByDescending(m => m.SavedAt)
            .ToListAsync(cancellationToken);

    public async Task<(bool Ok, string? Error, string Name)> SaveLiveAsync(
        string? name,
        CancellationToken cancellationToken)
    {
        if (!WorldMap.TryNormalizeName(name, out var display, out var normalized, out var error))
            return (false, error, display);

        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var bounds = await _bounds.GetAsync(cancellationToken);
        var livePaints = await _db.TerrainPaints.AsNoTracking().ToListAsync(cancellationToken);

        var map = await _db.WorldMaps
            .Include(m => m.Paints)
            .FirstOrDefaultAsync(m => m.NormalizedName == normalized, cancellationToken);

        if (map is null)
        {
            map = new WorldMap { Id = Guid.NewGuid(), Name = display, NormalizedName = normalized };
            _db.WorldMaps.Add(map);
        }
        else
        {
            map.Name = display;
            _db.WorldMapPaints.RemoveRange(map.Paints);
            map.Paints.Clear();
        }

        map.MinX = bounds.MinX;
        map.MinY = bounds.MinY;
        map.MaxX = bounds.MaxX;
        map.MaxY = bounds.MaxY;
        map.StretchX = bounds.StretchX;
        map.StretchY = bounds.StretchY;
        map.GeoId = WorldGeo.Normalize(bounds.GeoId);
        map.InlandWater = bounds.InlandWater;
        map.OutsideBlack = bounds.OutsideBlack;
        map.SavedAt = DateTimeOffset.UtcNow;
        map.WorldState = await WorldSaveState.CaptureAsync(_db, cancellationToken);
        foreach (var paint in livePaints)
        {
            map.Paints.Add(new WorldMapPaint
            {
                MapId = map.Id,
                X = paint.X,
                Y = paint.Y,
                Kind = paint.Kind
            });
        }


        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (true, null, display);
    }

    public async Task<(bool Ok, string? Error, string Name)> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var map = await _db.WorldMaps
            .AsNoTracking()
            .Include(m => m.Paints)
            .Include(m => m.ResourceFields)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (map is null)
            return (false, "Map was not found.", string.Empty);
        if (map.WorldState is null && await _db.Settlements.AnyAsync(cancellationToken))
            return (false, "This legacy map has no settlement state and cannot replace an active settlement world.", map.Name);

        if (!WorldBounds.TryValidate(map.MinX, map.MinY, map.MaxX, map.MaxY, map.StretchX, map.StretchY, out var error))
            return (false, error, map.Name);

        var bounds = await _bounds.GetAsync(cancellationToken);
        bounds.Set(map.MinX, map.MinY, map.MaxX, map.MaxY, map.StretchX, map.StretchY);
        bounds.GeoId = WorldGeo.Normalize(map.GeoId);
        bounds.InlandWater = map.InlandWater;
        bounds.OutsideBlack = map.OutsideBlack;

        var live = await _db.TerrainPaints.ToListAsync(cancellationToken);
        _db.TerrainPaints.RemoveRange(live);
        foreach (var paint in map.Paints)
        {
            _db.TerrainPaints.Add(new WorldTerrainPaint
            {
                X = paint.X,
                Y = paint.Y,
                Kind = paint.Kind
            });
        }


        await _db.SaveChangesAsync(cancellationToken);
        if (map.WorldState is not null)
            await WorldSaveState.RestoreAsync(_db, map.WorldState, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveByPrefixAsync("wallet:", cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Catalog, cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Terrain, cancellationToken);
        return (true, null, map.Name);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var map = await _db.WorldMaps.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (map is null)
            return false;

        _db.WorldMaps.Remove(map);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
