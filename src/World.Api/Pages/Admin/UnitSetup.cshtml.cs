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
    [BindProperty] public UnitInput NewUnit { get; set; } = new();
    public Guid? SubmittedClanId { get; private set; }

    public sealed class UnitInput
    {
        public Guid ClanId { get; set; }
        public string? Id { get; set; }
        public decimal InitialSecondsPerHex { get; set; } = 60;
        public bool IsAir { get; set; }
        public bool IsGround { get; set; }
        public bool IsWater { get; set; }
    }

    public async Task OnGetAsync(CancellationToken ct) =>
        Clans = await db.UnitClans.AsNoTracking().Include(c => c.Units)
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(ct);

    public async Task<IActionResult> OnPostAddUnitAsync(CancellationToken ct)
    {
        SubmittedClanId = NewUnit.ClanId;
        string id = NewUnit.Id?.Trim() ?? string.Empty;
        if (id.Length == 0 || id.Length > ClanUnit.MaxIdLength)
            ModelState.AddModelError("NewUnit.Id", $"Enter a unit ID between 1 and {ClanUnit.MaxIdLength} characters.");
        if (NewUnit.InitialSecondsPerHex < 0.01m || NewUnit.InitialSecondsPerHex > 9999999999.99m
            || decimal.Round(NewUnit.InitialSecondsPerHex, 2) != NewUnit.InitialSecondsPerHex)
            ModelState.AddModelError("NewUnit.InitialSecondsPerHex", "Enter positive seconds per hex with at most two decimal places.");
        if (!NewUnit.IsAir && !NewUnit.IsGround && !NewUnit.IsWater)
            ModelState.AddModelError("NewUnit.IsAir", "Select at least one movement type.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        if (!await db.UnitClans.AnyAsync(c => c.Id == NewUnit.ClanId, ct))
            return NotFound("Clan no longer exists.");
        if (await db.ClanUnits.AnyAsync(u => u.Id.ToLower() == id.ToLower(), ct))
            ModelState.AddModelError("NewUnit.Id", "This unit ID is already in use.");
        if (!ModelState.IsValid)
        {
            await OnGetAsync(ct);
            return Page();
        }
        db.ClanUnits.Add(new ClanUnit
        {
            Id = id, ClanId = NewUnit.ClanId, InitialSecondsPerHex = NewUnit.InitialSecondsPerHex,
            IsAir = NewUnit.IsAir, IsGround = NewUnit.IsGround, IsWater = NewUnit.IsWater,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        Message = $"Added unit: {id}.";
        return RedirectToPage();
    }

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
