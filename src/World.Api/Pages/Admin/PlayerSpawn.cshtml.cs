using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Infrastructure.Economy;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class PlayerSpawnModel(WorldDbContext db) : PageModel
{
    [BindProperty] public Guid? StartingCityId { get; set; }
    [TempData] public string? Message { get; set; }
    public List<WorldSettlement> Cities { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Cities = await db.Settlements.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        StartingCityId = (await db.PlayerSpawnSettings.FindAsync([1], ct))?.StartingCityId;
        if (StartingCityId.HasValue && !Cities.Any(s => s.Id == StartingCityId))
            Message = "The configured starting city was removed. Select a replacement before new players join.";
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        if (!ModelState.IsValid || !StartingCityId.HasValue
            || !await db.Settlements.AnyAsync(s => s.Id == StartingCityId.Value, ct))
        {
            Message = "Select an existing starting city.";
            return RedirectToPage();
        }
        var settings = await db.PlayerSpawnSettings.FindAsync([1], ct);
        if (settings is null)
        {
            settings = new PlayerSpawnSettings();
            db.PlayerSpawnSettings.Add(settings);
        }
        settings.StartingCityId = StartingCityId.Value;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        Message = "Saved. New players will fill available cities outward from this city in BFS distance order. Existing players keep their cities.";
        return RedirectToPage();
    }
}
