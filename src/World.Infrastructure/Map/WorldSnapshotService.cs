using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Domain.Map;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class WorldSnapshotService
{
    private readonly WorldBoundsService _bounds;
    private readonly WorldTerrainPaintService _paint;
    private readonly WorldPlayerService _players;
    private readonly WorldDbContext _db;

    public WorldSnapshotService(
        WorldBoundsService bounds,
        WorldTerrainPaintService paint,
        WorldPlayerService players,
        WorldDbContext db)
    {
        _bounds = bounds;
        _paint = paint;
        _players = players;
        _db = db;
    }

    public async Task<WorldSnapshotDto> BuildAsync(
        string playFabId,
        string? displayName,
        CancellationToken cancellationToken)
    {
        var (self, isNew) = await _players.GetOrAssignAsync(playFabId, displayName, cancellationToken);
        var bounds = await _bounds.GetAsync(cancellationToken);
        var paint = await _paint.GetMapAsync(cancellationToken);
        var others = await _players.ListAsync(cancellationToken);
        var resources = await _players.ListWalletAsync(self.PlayFabId, cancellationToken);
        var gameSettings = await _db.GameSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == 1, cancellationToken);
        int botDefenders = gameSettings?.BotHeadquarterInitialUnitCount ?? 10;
        var settlements = await _db.Settlements.AsNoTracking()
            .Select(s => new WorldSettlementDto(s.Id, s.Name, s.X, s.Y, s.OwnerPlayFabId,
                s.DefenderCount ?? (s.OwnerPlayFabId == null ? botDefenders : 0)))
            .ToListAsync(cancellationToken);

        return new WorldSnapshotDto
        {
            Bounds = new WorldSnapshotBoundsDto
            {
                MinX = bounds.MinX,
                MinY = bounds.MinY,
                MaxX = bounds.MaxX,
                MaxY = bounds.MaxY,
                StretchX = bounds.StretchX,
                StretchY = bounds.StretchY,
                GeoId = WorldGeo.Normalize(bounds.GeoId),
                InlandWater = bounds.InlandWater,
                OutsideBlack = bounds.OutsideBlack
            },
            Self = new WorldPlayerPositionDto(self.PlayFabId, self.X, self.Y, isNew, resources),
            Players = others
                .Where(p => p.PlayFabId != self.PlayFabId)
                .Select(p => new WorldSnapshotPlayerDto
                {
                    PlayFabId = p.PlayFabId,
                    DisplayName = p.DisplayName,
                    X = p.X,
                    Y = p.Y
                })
                .ToList(),
            Resources = resources,
            Settlements = settlements,
            BotHeadquarterInitialUnitCount = gameSettings?.BotHeadquarterInitialUnitCount ?? 10,
            LandBits = Convert.ToBase64String(PackBits(bounds, paint, TerrainPaintKind.Land)),
            VoidBits = Convert.ToBase64String(PackBits(bounds, paint, TerrainPaintKind.Void))
        };
    }

    public async Task<bool> HasPlayerAsync(string playFabId, CancellationToken cancellationToken)
    {
        return await _db.Players.AsNoTracking().AnyAsync(p => p.PlayFabId == playFabId, cancellationToken);
    }

    public async Task<WorldSnapshotDto> BuildPreviewAsync(CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        var paint = await _paint.GetMapAsync(cancellationToken);
        var players = await _players.ListAsync(cancellationToken);
        var gameSettings = await _db.GameSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == 1, cancellationToken);
        int botDefenders = gameSettings?.BotHeadquarterInitialUnitCount ?? 10;
        var settlements = await _db.Settlements.AsNoTracking()
            .Select(s => new WorldSettlementDto(s.Id, s.Name, s.X, s.Y, s.OwnerPlayFabId,
                s.DefenderCount ?? (s.OwnerPlayFabId == null ? botDefenders : 0)))
            .ToListAsync(cancellationToken);

        return new WorldSnapshotDto
        {
            Bounds = new WorldSnapshotBoundsDto
            {
                MinX = bounds.MinX, MinY = bounds.MinY, MaxX = bounds.MaxX, MaxY = bounds.MaxY,
                StretchX = bounds.StretchX, StretchY = bounds.StretchY,
                GeoId = WorldGeo.Normalize(bounds.GeoId), InlandWater = bounds.InlandWater,
                OutsideBlack = bounds.OutsideBlack
            },
            Self = null,
            Players = players.Select(p => new WorldSnapshotPlayerDto
            {
                PlayFabId = p.PlayFabId, DisplayName = p.DisplayName, X = p.X, Y = p.Y
            }).ToList(),
            Settlements = settlements,
            BotHeadquarterInitialUnitCount = gameSettings?.BotHeadquarterInitialUnitCount ?? 10,
            LandBits = Convert.ToBase64String(PackBits(bounds, paint, TerrainPaintKind.Land)),
            VoidBits = Convert.ToBase64String(PackBits(bounds, paint, TerrainPaintKind.Void))
        };
    }

    private static byte[] PackBits(
        WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind> paint,
        TerrainPaintKind match)
    {
        var width = bounds.MaxX - bounds.MinX + 1;
        var height = bounds.MaxY - bounds.MinY + 1;
        var count = width * height;
        var bits = new byte[(count + 7) / 8];
        var i = 0;
        for (var y = bounds.MinY; y <= bounds.MaxY; y++)
        {
            for (var x = bounds.MinX; x <= bounds.MaxX; x++, i++)
            {
                if (WorldTerrain.ResolveKind(x, y, bounds, paint) != match)
                    continue;
                bits[i >> 3] |= (byte)(1 << (i & 7));
            }
        }

        return bits;
    }
}
