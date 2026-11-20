using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Controllers;

[ApiController]
[Route("api/map")]
public sealed class MapController : ControllerBase
{
    private readonly WorldDbContext _db;

    public MapController(WorldDbContext db)
    {
        _db = db;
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
