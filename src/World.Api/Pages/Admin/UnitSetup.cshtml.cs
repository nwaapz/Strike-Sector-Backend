using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Team;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class UnitSetupModel(WorldDbContext db) : PageModel
{
    [BindProperty] public string? ClanName { get; set; }
    [TempData] public string? Message { get; set; }
    public List<UnitClan> Clans { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct) =>
        Clans = await db.UnitClans.AsNoTracking().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        string name = ClanName?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Length > UnitClan.MaxNameLength)
            ModelState.AddModelError(nameof(ClanName), $"Enter a clan name between 1 and {UnitClan.MaxNameLength} characters.");
        if (!ModelState.IsValid)
        {
            await OnGetAsync(ct);
            return Page();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        if (await db.UnitClans.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct))
        {
            ModelState.AddModelError(nameof(ClanName), "A clan with this name already exists.");
            await OnGetAsync(ct);
            return Page();
        }
        db.UnitClans.Add(new UnitClan { Id = Guid.NewGuid(), Name = name, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        Message = $"Added clan: {name}.";
        return RedirectToPage();
    }
}
