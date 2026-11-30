using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldBoundsService
{
    private readonly WorldDbContext _db;
    private readonly WorldCache _cache;

    public WorldBoundsService(WorldDbContext db, WorldCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<WorldBounds> GetAsync(CancellationToken cancellationToken)
    {
        var local = _db.Bounds.Local.FirstOrDefault(b => b.Id == WorldBounds.SingletonId);
        if (local is not null)
            return local;

        var cached = await _cache.GetJsonAsync<WorldBounds>(WorldCacheKeys.Bounds, cancellationToken);
        if (cached is not null)
        {
            cached.Id = WorldBounds.SingletonId;
            _db.Bounds.Attach(cached);
            return cached;
        }

        var bounds = await _db.Bounds
            .FirstOrDefaultAsync(b => b.Id == WorldBounds.SingletonId, cancellationToken);
        if (bounds is not null)
        {
            await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
            return bounds;
        }

        bounds = WorldBounds.Default();
        _db.Bounds.Add(bounds);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
        return bounds;
    }

    public async Task<(bool Ok, string? Error, WorldBounds Bounds)> UpdateAsync(
        int minX,
        int minY,
        int maxX,
        int maxY,
        float stretchX,
        float stretchY,
        CancellationToken cancellationToken)
    {
        if (!WorldBounds.TryValidate(minX, minY, maxX, maxY, stretchX, stretchY, out var error))
            return (false, error, await GetAsync(cancellationToken));

        var bounds = await GetAsync(cancellationToken);
        bounds.Set(minX, minY, maxX, maxY, stretchX, stretchY);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
        return (true, null, bounds);
    }

    public async Task SetGeoAsync(string? geoId, CancellationToken cancellationToken)
    {
        var bounds = await GetAsync(cancellationToken);
        var next = WorldGeo.Normalize(geoId);
        if (!string.Equals(bounds.GeoId, next, StringComparison.Ordinal))
        {
            var stillDefault = bounds.OutsideBlack == (bounds.GeoId == WorldGeo.Ukraine);
            bounds.GeoId = next;
            if (stillDefault)
                bounds.OutsideBlack = next == WorldGeo.Ukraine;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
    }

    public async Task SetInlandWaterAsync(bool enabled, CancellationToken cancellationToken)
    {
        var bounds = await GetAsync(cancellationToken);
        bounds.InlandWater = enabled;
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
    }

    public async Task SetOutsideBlackAsync(bool enabled, CancellationToken cancellationToken)
    {
        var bounds = await GetAsync(cancellationToken);
        bounds.OutsideBlack = enabled;
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Bounds, bounds, cancellationToken);
    }
}
