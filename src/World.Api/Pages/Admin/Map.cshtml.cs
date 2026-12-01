using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class MapModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly WorldBoundsService _bounds;
    private readonly WorldTerrainPaintService _paint;
    private readonly WorldMapCatalogService _maps;
    private readonly WorldDbContext _db;

    public MapModel(
        WorldBoundsService bounds,
        WorldTerrainPaintService paint,
        WorldMapCatalogService maps,
        WorldDbContext db)
    {
        _bounds = bounds;
        _paint = paint;
        _maps = maps;
        _db = db;
    }

    public int MinX { get; private set; }
    public int MinY { get; private set; }
    public int MaxX { get; private set; }
    public int MaxY { get; private set; }
    public float StretchX { get; private set; } = 1f;
    public float StretchY { get; private set; } = 1f;
    public string GeoId { get; private set; } = WorldGeo.DefaultId;
    public bool InlandWater { get; private set; } = true;
    public bool OutsideBlack { get; private set; }
    public int MainlandHexes { get; private set; }
    public string PlayersJson { get; private set; } = "[]";
    public int SettlementCount { get; private set; }
    public string PaintsJson { get; private set; } = "[]";

    [BindProperty]
    public string MapName { get; set; } = string.Empty;

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public bool Saved { get; set; }

    public async Task OnGetAsync(string? name, CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        var paint = await _paint.GetMapAsync(cancellationToken);
        MinX = bounds.MinX;
        MinY = bounds.MinY;
        MaxX = bounds.MaxX;
        MaxY = bounds.MaxY;
        StretchX = bounds.StretchX;
        StretchY = bounds.StretchY;
        GeoId = WorldGeo.Normalize(bounds.GeoId);
        InlandWater = bounds.InlandWater;
        OutsideBlack = bounds.OutsideBlack;
        MainlandHexes = WorldTerrain.CountMainlandCells(bounds, paint);
        PaintsJson = JsonSerializer.Serialize(
            paint.Select(p => new { x = p.Key.X, y = p.Key.Y, kind = TerrainPaintKindNames.ToJson(p.Value) }),
            JsonOptions);

        if (!string.IsNullOrWhiteSpace(name))
            MapName = name.Trim();

        var settlements = await _db.Settlements.AsNoTracking().ToListAsync(cancellationToken);
        SettlementCount = settlements.Count;
        PlayersJson = JsonSerializer.Serialize(settlements.Select(s => new
        {
            PlayFabId = s.OwnerPlayFabId ?? s.Id.ToString(),
            DisplayName = s.Name,
            s.X,
            s.Y
        }), JsonOptions);
    }

    public async Task<IActionResult> OnGetSettlementsAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var settlements = await _db.Settlements.AsNoTracking()
            .Select(s => new { playFabId = s.OwnerPlayFabId ?? s.Id.ToString(), displayName = s.Name, x = s.X, y = s.Y })
            .ToListAsync(cancellationToken);
        return new JsonResult(new { settlements, count = settlements.Count });
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        var result = await _maps.SaveLiveAsync(MapName, cancellationToken);
        Saved = result.Ok;
        Message = result.Ok ? $"Saved “{result.Name}”." : result.Error;
        return RedirectToPage(new { name = result.Name });
    }

    public async Task<IActionResult> OnPostSetGeoAsync(string geoId, string? mapName, CancellationToken cancellationToken)
    {
        await _bounds.SetGeoAsync(geoId, cancellationToken);
        return RedirectToPage(new { name = mapName });
    }

    public async Task<IActionResult> OnPostSetInlandWaterAsync(bool enabled, string? mapName, CancellationToken cancellationToken)
    {
        await _bounds.SetInlandWaterAsync(enabled, cancellationToken);
        return RedirectToPage(new { name = mapName });
    }

    public async Task<IActionResult> OnPostSetOutsideBlackAsync(bool enabled, string? mapName, CancellationToken cancellationToken)
    {
        await _bounds.SetOutsideBlackAsync(enabled, cancellationToken);
        return RedirectToPage(new { name = mapName });
    }


    public async Task<IActionResult> OnPostPaintAsync([FromBody] PaintHexRequest request, CancellationToken cancellationToken)
    {
        var result = await _paint.PaintAsync(request.X, request.Y, request.PaintVoid, cancellationToken);
        if (!result.Ok)
            return BadRequest(new { error = result.Error });

        return new JsonResult(new
        {
            kind = TerrainPaintKindNames.ToJson(result.Kind),
            isLand = result.Kind == TerrainPaintKind.Land,
            mainlandHexes = result.MainlandHexes
        });
    }


    public sealed class PaintHexRequest
    {
        public int X { get; set; }
        public int Y { get; set; }
        public bool PaintVoid { get; set; }
    }

}
