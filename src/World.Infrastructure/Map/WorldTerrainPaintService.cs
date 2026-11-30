using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldTerrainPaintService
{
    private readonly WorldDbContext _db;
    private readonly WorldBoundsService _bounds;
    private readonly WorldCache _cache;

    public WorldTerrainPaintService(WorldDbContext db, WorldBoundsService bounds, WorldCache cache)
    {
        _db = db;
        _bounds = bounds;
        _cache = cache;
    }

    public async Task<Dictionary<(int X, int Y), TerrainPaintKind>> GetMapAsync(CancellationToken cancellationToken)
    {
        var cached = await _cache.GetJsonAsync<List<TerrainPaintRow>>(WorldCacheKeys.Terrain, cancellationToken);
        if (cached is not null)
            return cached.ToDictionary(p => (p.X, p.Y), p => p.Kind);

        var rows = await _db.TerrainPaints.AsNoTracking().ToListAsync(cancellationToken);
        await _cache.SetJsonAsync(
            WorldCacheKeys.Terrain,
            rows.Select(p => new TerrainPaintRow { X = p.X, Y = p.Y, Kind = p.Kind }).ToList(),
            cancellationToken);
        return rows.ToDictionary(p => (p.X, p.Y), p => p.Kind);
    }

    public async Task<(bool Ok, string? Error, TerrainPaintKind Kind, int MainlandHexes)> PaintAsync(
        int x,
        int y,
        bool paintVoid,
        CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        if (x < bounds.MinX || x > bounds.MaxX || y < bounds.MinY || y > bounds.MaxY)
            return (false, "Hex is outside world bounds.", TerrainPaintKind.Water, 0);

        var paint = await GetMapAsync(cancellationToken);
        var naturalLand = WorldTerrain.IsLand(x, y, bounds);
        var naturalKind = naturalLand ? TerrainPaintKind.Land : TerrainPaintKind.Water;
        var hasPaint = paint.TryGetValue((x, y), out var current);
        var currentKind = hasPaint ? current : naturalKind;

        TerrainPaintKind next;
        if (paintVoid)
            next = currentKind == TerrainPaintKind.Void ? naturalKind : TerrainPaintKind.Void;
        else if (currentKind == TerrainPaintKind.Void)
            next = naturalKind;
        else
            next = currentKind == TerrainPaintKind.Land ? TerrainPaintKind.Water : TerrainPaintKind.Land;

        var row = await _db.TerrainPaints.FirstOrDefaultAsync(p => p.X == x && p.Y == y, cancellationToken);
        if (next == naturalKind)
        {
            if (row is not null)
                _db.TerrainPaints.Remove(row);
            paint.Remove((x, y));
        }
        else if (row is null)
        {
            _db.TerrainPaints.Add(new WorldTerrainPaint { X = x, Y = y, Kind = next });
            paint[(x, y)] = next;
        }
        else
        {
            row.Kind = next;
            paint[(x, y)] = next;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await SetTerrainCacheAsync(paint, cancellationToken);
        var mainland = WorldTerrain.CountMainlandCells(bounds, paint);
        return (true, null, next, mainland);
    }

    public Task InvalidateCacheAsync(CancellationToken cancellationToken) =>
        _cache.RemoveAsync(WorldCacheKeys.Terrain, cancellationToken);

    private Task SetTerrainCacheAsync(
        Dictionary<(int X, int Y), TerrainPaintKind> paint,
        CancellationToken cancellationToken) =>
        _cache.SetJsonAsync(
            WorldCacheKeys.Terrain,
            paint.Select(p => new TerrainPaintRow { X = p.Key.X, Y = p.Key.Y, Kind = p.Value }).ToList(),
            cancellationToken);

    private sealed class TerrainPaintRow
    {
        public int X { get; set; }
        public int Y { get; set; }
        public TerrainPaintKind Kind { get; set; }
    }
}
