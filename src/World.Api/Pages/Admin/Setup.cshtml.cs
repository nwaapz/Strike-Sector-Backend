using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class SetupModel : PageModel
{
    private readonly WorldBoundsService _bounds;
    private readonly WorldTerrainPaintService _paint;

    public SetupModel(WorldBoundsService bounds, WorldTerrainPaintService paint)
    {
        _bounds = bounds;
        _paint = paint;
    }

    [BindProperty]
    public int MinX { get; set; }

    [BindProperty]
    public int MinY { get; set; }

    [BindProperty]
    public int MaxX { get; set; }

    [BindProperty]
    public int MaxY { get; set; }

    [BindProperty]
    public float StretchX { get; set; } = 1f;

    [BindProperty]
    public float StretchY { get; set; } = 1f;

    public string? Message { get; set; }
    public bool Saved { get; set; }
    public int MainlandHexes { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var result = await _bounds.UpdateAsync(MinX, MinY, MaxX, MaxY, StretchX, StretchY, cancellationToken);
        MinX = result.Bounds.MinX;
        MinY = result.Bounds.MinY;
        MaxX = result.Bounds.MaxX;
        MaxY = result.Bounds.MaxY;
        StretchX = result.Bounds.StretchX;
        StretchY = result.Bounds.StretchY;
        var paint = await _paint.GetMapAsync(cancellationToken);
        MainlandHexes = WorldTerrain.CountMainlandCells(result.Bounds, paint);
        Saved = result.Ok;
        Message = result.Ok ? "World bounds saved." : result.Error;
        return Page();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        MinX = bounds.MinX;
        MinY = bounds.MinY;
        MaxX = bounds.MaxX;
        MaxY = bounds.MaxY;
        StretchX = bounds.StretchX;
        StretchY = bounds.StretchY;
        var paint = await _paint.GetMapAsync(cancellationToken);
        MainlandHexes = WorldTerrain.CountMainlandCells(bounds, paint);
    }
}
