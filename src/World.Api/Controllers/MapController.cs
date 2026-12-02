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
