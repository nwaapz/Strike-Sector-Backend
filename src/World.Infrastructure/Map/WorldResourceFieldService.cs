using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldResourceFieldService
{
    private readonly WorldDbContext _db;
    private readonly WorldBoundsService _bounds;
    private readonly WorldTerrainPaintService _paint;
    private readonly WorldCache _cache;

    public WorldResourceFieldService(
        WorldDbContext db,
        WorldBoundsService bounds,
        WorldTerrainPaintService paint,
        WorldCache cache)
    {
        _db = db;
        _bounds = bounds;
        _paint = paint;
        _cache = cache;
    }

    public async Task<List<WorldResourceField>> ListAsync(CancellationToken cancellationToken)
    {
        var cached = await _cache.GetJsonAsync<List<WorldResourceField>>(WorldCacheKeys.Fields, cancellationToken);
        if (cached is not null)
            return cached;

        var rows = await _db.ResourceFields.AsNoTracking().ToListAsync(cancellationToken);
        await _cache.SetJsonAsync(WorldCacheKeys.Fields, rows, cancellationToken);
        return rows;
    }

    public async Task<(bool Ok, string? Error, Guid? ResourceId)> PaintAsync(
        int x,
        int y,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        if (x < bounds.MinX || x > bounds.MaxX || y < bounds.MinY || y > bounds.MaxY)
            return (false, "Hex is outside world bounds.", null);

        var row = await _db.ResourceFields.FirstOrDefaultAsync(f => f.X == x && f.Y == y, cancellationToken);
        if (resourceId is null || resourceId == Guid.Empty)
        {
            if (row is not null)
            {
                _db.ResourceFields.Remove(row);
                await _db.SaveChangesAsync(cancellationToken);
                await _cache.RemoveAsync(WorldCacheKeys.Fields, cancellationToken);
            }

            return (true, null, null);
        }

        var terrain = await _paint.GetMapAsync(cancellationToken);
        if (!WorldTerrain.IsLand(x, y, bounds, terrain))
            return (false, "Only land hexes can be a resource field.", null);

        var resource = await _db.ResourceDefinitions
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == resourceId, cancellationToken);
        if (resource is null)
            return (false, "Resource not found.", null);
        if (resource.PaintDigit is null)
            return (false, "Assign a digit to this resource first.", null);
        if (row is not null && row.ResourceDefinitionId == resourceId)
        {
            _db.ResourceFields.Remove(row);
            await _db.SaveChangesAsync(cancellationToken);
            await _cache.RemoveAsync(WorldCacheKeys.Fields, cancellationToken);
            return (true, null, null);
        }

        if (row is null)
        {
            _db.ResourceFields.Add(new WorldResourceField
            {
                X = x,
                Y = y,
                ResourceDefinitionId = resourceId.Value
            });
        }
        else
        {
            row.ResourceDefinitionId = resourceId.Value;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Fields, cancellationToken);
        return (true, null, resourceId);
    }
}
