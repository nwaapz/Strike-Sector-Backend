using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Contracts;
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

    public MapController(WorldDbContext db, WorldBoundsService bounds, WorldPlayerService players)
    {
        _db = db;
        _bounds = bounds;
        _players = players;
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
        [FromBody] AttackPreviewRequest request, CancellationToken cancellationToken)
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
        var units = await _db.ClanUnits.AsNoTracking().Where(u => u.ClanId == clan.Id && ids.Contains(u.Id)).ToListAsync(cancellationToken);
        if (units.Count != ids.Count) return BadRequest("The deck contains an invalid unit for this clan.");
        int distance = StrikeSector.World.Domain.Map.WorldTerrain.HexDistance(player.X, player.Y, city.X, city.Y);
        var slowest = units.OrderByDescending(u => u.InitialSecondsPerHex).First();
        return Ok(new { cityId, distanceHexes = distance, slowestUnitId = slowest.Id,
            durationSeconds = (long)Math.Ceiling(distance * slowest.InitialSecondsPerHex) });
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
