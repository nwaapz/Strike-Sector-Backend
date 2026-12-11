using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Map;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/map")]
public sealed class MapController : ControllerBase
{
    private readonly WorldDbContext _db;
    private readonly WorldBoundsService _bounds;
    private readonly WorldPlayerService _players;
    private readonly WorldTerrainPaintService _paint;

    public MapController(WorldDbContext db, WorldBoundsService bounds, WorldPlayerService players,
        WorldTerrainPaintService paint)
    {
        _db = db;
        _bounds = bounds;
        _players = players;
        _paint = paint;
    }

    [HttpGet("player-position")]
    public async Task<ActionResult<WorldPlayerPositionDto>> GetPlayerPosition(CancellationToken cancellationToken)
    {
        var playFabId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playFabId))
            return Unauthorized();

        var displayName = User.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? User.FindFirstValue(ClaimTypes.Name);

        try
        {
            var (player, isNew) = await _players.GetOrAssignAsync(playFabId, displayName, cancellationToken);
            var resources = await _players.ListWalletAsync(player.PlayFabId, cancellationToken);
            return Ok(new WorldPlayerPositionDto(player.PlayFabId, player.X, player.Y, isNew, resources));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("starting-cities")]
    public async Task<ActionResult<IReadOnlyList<WorldStartingCityDto>>> GetStartingCities(
        CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 100)
    {
        return Ok(await _players.ListAvailableStartingCitiesAsync(cancellationToken, offset, limit));
    }

    [HttpPost("starting-city")]
    public async Task<ActionResult<WorldPlayerPositionDto>> ChooseStartingCity(
        [FromBody] ChooseStartingCityRequest request,
        CancellationToken cancellationToken)
    {
        var playFabId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playFabId))
            return Unauthorized();
        if (request is null || request.CityId == Guid.Empty)
            return BadRequest("Choose a starting city.");

        var displayName = User.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? User.FindFirstValue(ClaimTypes.Name);
        try
        {
            var (player, isNew) = await _players.GetOrAssignAsync(
                playFabId, displayName, cancellationToken, request.CityId);
            var resources = await _players.ListWalletAsync(player.PlayFabId, cancellationToken);
            return Ok(new WorldPlayerPositionDto(player.PlayFabId, player.X, player.Y, isNew, resources));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    public sealed record ChooseStartingCityRequest(Guid CityId);

    [HttpGet("cities/{cityId:guid}/resources")]
    public async Task<IActionResult> GetCityResources(Guid cityId, CancellationToken cancellationToken)
    {
        var city = await _db.Settlements.AsNoTracking()
            .Where(s => s.Id == cityId)
            .Select(s => new { s.Id, s.OwnerPlayFabId })
            .SingleOrDefaultAsync(cancellationToken);
        if (city is null) return NotFound("City no longer exists.");

        var resources = await _db.ResourceDefinitions.AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .Select(resource => new
            {
                resource.Name,
                Amount = city.OwnerPlayFabId == null ? 0L : _db.PlayerResources
                    .Where(wallet => wallet.PlayFabId == city.OwnerPlayFabId && wallet.ResourceDefinitionId == resource.Id)
                    .Select(wallet => (long?)wallet.Amount).FirstOrDefault() ?? 0L,
                ProductionPerTick = _db.SettlementProduction
                    .Where(rate => rate.SettlementId == city.Id && rate.ResourceDefinitionId == resource.Id)
                    .Select(rate => (int?)rate.AmountPerTick).FirstOrDefault()
                    ?? resource.ProductionAmountPerTick
            })
            .ToListAsync(cancellationToken);
        return Ok(new { CityId = city.Id, Resources = resources });
    }

    [HttpGet("bounds")]
    public async Task<ActionResult<WorldBoundsDto>> GetBounds(CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        return Ok(new WorldBoundsDto(bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
    }

    [HttpGet("cities/{cityId:guid}/attack-duration")]
    public async Task<IActionResult> GetAttackDuration(Guid cityId,
        [FromServices] IConfiguration configuration, CancellationToken cancellationToken)
    {
        var playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId))
            return Unauthorized();
        var player = await _db.Players.AsNoTracking()
            .SingleOrDefaultAsync(p => p.PlayFabId == playerId, cancellationToken);
        if (player is null)
            return Conflict("Load your city before requesting travel time.");
        var city = await _db.Settlements.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == cityId, cancellationToken);
        if (city is null)
            return NotFound("City no longer exists.");
        if (city.OwnerPlayFabId == playerId || (city.X == player.X && city.Y == player.Y))
            return BadRequest("You cannot attack your own city.");

        int secondsPerHex = await _db.TravelSettings.AsNoTracking()
            .Where(s => s.Id == 1).Select(s => (int?)s.SecondsPerHex)
            .SingleOrDefaultAsync(cancellationToken)
            ?? configuration.GetValue<int>("Travel:SecondsPerHex", 60);
        if (secondsPerHex <= 0)
            return Problem("Travel:SecondsPerHex must be positive.");
        int distance = StrikeSector.World.Domain.Map.WorldTerrain.HexDistance(player.X, player.Y, city.X, city.Y);
        return Ok(new { cityId = city.Id, distanceHexes = distance,
            durationSeconds = (long)distance * secondsPerHex });
    }

    [HttpGet("unit-catalog")]
    public async Task<IActionResult> GetUnitCatalog([FromQuery] string clanName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clanName))
            return BadRequest("A player clan is required.");
        var clan = await _db.UnitClans.AsNoTracking().Include(c => c.Units)
            .SingleOrDefaultAsync(c => c.Name.ToLower() == clanName.Trim().ToLower(), cancellationToken);
        if (clan is null)
            return NotFound("Player clan is not configured on the server.");
        return Ok(new UnitCatalogDto
        {
            ClanId = clan.Id, ClanName = clan.Name,
            Units = clan.Units.OrderBy(u => u.Id).Select(u => new UnitCatalogEntryDto
            {
                Id = u.Id, SecondsPerHex = u.InitialSecondsPerHex,
                IsAir = u.IsAir, IsGround = u.IsGround, IsWater = u.IsWater
            }).ToList()
        });
    }

    private sealed class UnitCatalogDto
    {
        public Guid ClanId { get; init; }
        public string ClanName { get; init; } = string.Empty;
        public List<UnitCatalogEntryDto> Units { get; init; } = [];
    }

    private sealed class UnitCatalogEntryDto
    {
        public string Id { get; init; } = string.Empty;
        public decimal SecondsPerHex { get; init; }
        public bool IsAir { get; init; }
        public bool IsGround { get; init; }
        public bool IsWater { get; init; }
    }

    [HttpPost("cities/{cityId:guid}/attack-preview")]
    public async Task<IActionResult> PreviewAttack(Guid cityId, [FromQuery] string clanName,
        [FromBody] AttackPreviewRequest request,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies, CancellationToken cancellationToken)
    {
        var playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(clanName) || request?.Units is null || request.Units.Count == 0)
            return BadRequest("Select at least one unit.");
        var player = await _db.Players.AsNoTracking().SingleOrDefaultAsync(p => p.PlayFabId == playerId, cancellationToken);
        var city = await _db.Settlements.AsNoTracking().SingleOrDefaultAsync(s => s.Id == cityId, cancellationToken);
        if (player is null || city is null) return NotFound("Player or target city no longer exists.");
        if (city.OwnerPlayFabId == playerId || (city.X == player.X && city.Y == player.Y)) return BadRequest("You cannot attack your own city.");
        var clan = await _db.UnitClans.AsNoTracking().SingleOrDefaultAsync(c => c.Name.ToLower() == clanName.Trim().ToLower(), cancellationToken);
        if (clan is null) return NotFound("Player clan is not configured on the server.");
        var ids = request.Units.Where(u => u.Amount > 0).Select(u => u.UnitId).Distinct().ToList();
        if (ids.Count == 0 || request.Units.Count > 128 || request.Units.Any(u => u.Amount <= 0))
            return BadRequest("Select positive unit quantities.");
        var units = await _db.ClanUnits.AsNoTracking().Where(u => u.ClanId == clan.Id && ids.Contains(u.Id)).ToListAsync(cancellationToken);
        if (units.Count != ids.Count) return BadRequest("The deck contains an invalid unit for this clan.");
        var bounds = await _bounds.GetAsync(cancellationToken);
        var paint = await _paint.GetMapAsync(cancellationToken);
        bool allAir = units.All(u => u.IsAir && !u.IsGround && !u.IsWater);
        var path = FindRoute(player.X, player.Y, city.X, city.Y, bounds, paint,
                units.All(u => u.IsAir || u.IsGround), units.All(u => u.IsAir || u.IsWater), allAir);
        if (path is null)
            return Conflict("No valid route exists for the selected units.");
        int distance = path.Length / 2 - 1;
        var slowest = units.OrderByDescending(u => u.InitialSecondsPerHex).First();
        if (slowest.InitialSecondsPerHex <= 0) return Conflict("Unit speed must be positive.");
        string token;
        try { token = armies.Preview(playerId, path, (double)slowest.InitialSecondsPerHex,
            System.Text.Json.JsonSerializer.Serialize(new { clan.Id, request.Units, cityId })); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        return Ok(new { cityId, token, path, distanceHexes = distance, slowestUnitId = slowest.Id,
            routeLengthHexes = distance,
            durationSeconds = (long)Math.Ceiling(distance * slowest.InitialSecondsPerHex) });
    }

    private static int[]? FindRoute(int startX, int startY, int targetX, int targetY,
        WorldBounds bounds, IReadOnlyDictionary<(int X, int Y), TerrainPaintKind> paint,
        bool canAllLand, bool canAllWater, bool allAir)
    {
        if (!allAir && (!CanEnter(startX, startY, bounds, paint, canAllLand, canAllWater) ||
            !CanEnter(targetX, targetY, bounds, paint, canAllLand, canAllWater)))
            return null;

        var start = (X: startX, Y: startY);
        var target = (X: targetX, Y: targetY);
        var distances = new Dictionary<(int X, int Y), int> { [start] = 0 };
        var queue = new Queue<(int X, int Y)>();
        var parents = new Dictionary<(int X, int Y), (int X, int Y)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == target)
            {
                var cells = new List<(int X, int Y)> { current };
                while (current != start) { current = parents[current]; cells.Add(current); }
                cells.Reverse();
                return cells.SelectMany(c => new[] { c.X, c.Y }).ToArray();
            }
            foreach (var next in Neighbors(current.X, current.Y))
            {
                if (next.X < bounds.MinX || next.X > bounds.MaxX || next.Y < bounds.MinY || next.Y > bounds.MaxY ||
                    distances.ContainsKey(next) || (!allAir && !CanEnter(next.X, next.Y, bounds, paint, canAllLand, canAllWater)))
                    continue;
                distances[next] = distances[current] + 1;
                parents[next] = current;
                queue.Enqueue(next);
            }
        }
        return null;
    }

    public sealed class LaunchRequest { public string Token { get; init; } = ""; }
    [HttpPost("armies")]
    public async Task<IActionResult> LaunchArmy([FromBody] LaunchRequest request,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(owner)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Token)) return BadRequest("Preview token is required.");
        try { return Ok(new { id = await armies.LaunchAndPublishAsync(owner, request.Token) }); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
    }

    [HttpPost("armies/{id:long}/return")]
    public async Task<IActionResult> ReturnArmy(long id,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(owner)) return Unauthorized();
        try { await armies.ReturnAndPublishAsync(owner, id); return Ok(); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
    }

    [HttpGet("armies/history")]
    public IActionResult ArmyHistory([FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrEmpty(owner) ? Unauthorized() : Ok(armies.History(owner));
    }

    private static bool CanEnter(int x, int y, WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind> paint, bool canAllLand, bool canAllWater)
    {
        var kind = WorldTerrain.ResolveKind(x, y, bounds, paint);
        return kind == TerrainPaintKind.Land ? canAllLand : kind == TerrainPaintKind.Water && canAllWater;
    }

    private static IEnumerable<(int X, int Y)> Neighbors(int x, int y)
    {
        var offsets = (x & 1) == 0
            ? new[] { (Dx: 1, Dy: 0), (Dx: 1, Dy: -1), (Dx: 0, Dy: -1), (Dx: -1, Dy: -1), (Dx: -1, Dy: 0), (Dx: 0, Dy: 1) }
            : new[] { (Dx: 1, Dy: 1), (Dx: 1, Dy: 0), (Dx: 0, Dy: -1), (Dx: -1, Dy: 0), (Dx: -1, Dy: 1), (Dx: 0, Dy: 1) };
        for (int i = 0; i < offsets.Length; i++)
            yield return (x + offsets[i].Dx, y + offsets[i].Dy);
    }

    public sealed class AttackPreviewRequest
    {
        public List<AttackPreviewUnit> Units { get; init; } = [];
    }

    public sealed class AttackPreviewUnit
    {
        public string UnitId { get; init; } = string.Empty;
        public int Amount { get; init; }
    }

    [HttpGet("viewport")]
    public async Task<ActionResult<MapViewportDto>> GetViewport(
        [FromQuery] int minX,
        [FromQuery] int minY,
        [FromQuery] int maxX,
        [FromQuery] int maxY,
        CancellationToken cancellationToken)
    {
        if (maxX < minX || maxY < minY)
            return BadRequest("Viewport max must be greater than or equal to min.");

        if (maxX - minX > 64 || maxY - minY > 64)
            return BadRequest("Viewport is too large.");

        var bounds = await _bounds.GetAsync(cancellationToken);
        minX = Math.Clamp(minX, bounds.MinX, bounds.MaxX);
        minY = Math.Clamp(minY, bounds.MinY, bounds.MaxY);
        maxX = Math.Clamp(maxX, bounds.MinX, bounds.MaxX);
        maxY = Math.Clamp(maxY, bounds.MinY, bounds.MaxY);
        if (maxX < minX || maxY < minY)
            return BadRequest("Viewport is outside world bounds.");

        var tiles = await _db.Tiles
            .AsNoTracking()
            .Where(t => t.X >= minX && t.X <= maxX && t.Y >= minY && t.Y <= maxY)
            .Select(t => new TileDto(
                t.Id,
                t.X,
                t.Y,
                t.OwnerTeam,
                t.Station == null
                    ? null
                    : new StationDto(t.Station.Id, t.Station.Type, t.Station.OwnerTeam, t.Station.PlayerId)))
            .ToListAsync(cancellationToken);

        return Ok(new MapViewportDto(tiles));
    }
}
