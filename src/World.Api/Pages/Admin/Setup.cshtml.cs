using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Map;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Infrastructure.Economy;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class SetupModel : PageModel
{
    private readonly WorldBoundsService _bounds;
    private readonly WorldTerrainPaintService _paint;
    private readonly WorldDbContext _db;
    private readonly IConfiguration _configuration;

    public SetupModel(WorldBoundsService bounds, WorldTerrainPaintService paint,
        WorldDbContext db, IConfiguration configuration)
    {
        _bounds = bounds;
        _paint = paint;
        _db = db;
        _configuration = configuration;
    }

    [BindProperty]
    public int SecondsPerHex { get; set; }

    private async Task<int> LoadTravelSecondsAsync(CancellationToken ct) =>
        await _db.TravelSettings.AsNoTracking().Where(s => s.Id == 1)
            .Select(s => (int?)s.SecondsPerHex).SingleOrDefaultAsync(ct)
        ?? _configuration.GetValue<int>("Travel:SecondsPerHex", 60);

    public async Task<IActionResult> OnPostTravelAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || SecondsPerHex <= 0)
        {
            ModelState.AddModelError(nameof(SecondsPerHex), "Enter a whole number of seconds between 1 and 2147483647.");
            await LoadAsync(cancellationToken);
            return Page();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var settings = await _db.TravelSettings.FindAsync([1], cancellationToken);
        if (settings is null)
        {
            settings = new WorldTravelSettings();
            _db.TravelSettings.Add(settings);
        }
        settings.SecondsPerHex = SecondsPerHex;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Saved = true;
        Message = "Travel duration saved. New duration calculations use this value immediately.";
        await LoadAsync(cancellationToken);
        return Page();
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
        SecondsPerHex = await LoadTravelSecondsAsync(cancellationToken);
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        SecondsPerHex = await LoadTravelSecondsAsync(cancellationToken);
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
