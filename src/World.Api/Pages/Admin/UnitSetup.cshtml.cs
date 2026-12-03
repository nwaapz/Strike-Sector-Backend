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

    public async Task<IActionResult> OnPostUpdateUnitAsync(
        string originalId, UnitInput unit, CancellationToken ct)
    {
        originalId = originalId?.Trim() ?? string.Empty;
        unit.Id = unit.Id?.Trim();
        SubmittedClanId = unit.ClanId;
        ValidateUnit(unit, "Unit");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var existing = await db.ClanUnits.SingleOrDefaultAsync(u => u.Id == originalId, ct);
        if (existing is null)
            return NotFound("Unit no longer exists.");
        if (existing.ClanId != unit.ClanId)
            return BadRequest("A unit cannot be moved between clans from this form.");
        if (!string.Equals(originalId, unit.Id, StringComparison.OrdinalIgnoreCase) &&
            await db.ClanUnits.AnyAsync(u => u.Id != originalId && u.Id.ToLower() == unit.Id!.ToLower(), ct))
            ModelState.AddModelError("Unit.Id", "This unit ID is already in use.");
        if (!ModelState.IsValid)
        {
            await OnGetAsync(ct);
            return Page();
        }

        // IDs are the persisted key, so replace the row when the admin renames it.
        if (!string.Equals(originalId, unit.Id, StringComparison.Ordinal))
        {
            db.ClanUnits.Remove(existing);
            await db.SaveChangesAsync(ct);
            existing = new ClanUnit
            {
                Id = unit.Id!, ClanId = unit.ClanId, CreatedAt = existing.CreatedAt
            };
            db.ClanUnits.Add(existing);
        }
        existing.InitialSecondsPerHex = unit.InitialSecondsPerHex;
        existing.IsAir = unit.IsAir;
        existing.IsGround = unit.IsGround;
        existing.IsWater = unit.IsWater;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        Message = $"Saved unit: {unit.Id}.";
        return RedirectToPage();
    }

    private void ValidateUnit(UnitInput unit, string prefix)
    {
        string id = unit.Id?.Trim() ?? string.Empty;
        if (id.Length == 0 || id.Length > ClanUnit.MaxIdLength)
            ModelState.AddModelError($"{prefix}.Id", $"Enter a unit ID between 1 and {ClanUnit.MaxIdLength} characters.");
        if (unit.InitialSecondsPerHex < 0.01m || unit.InitialSecondsPerHex > 9999999999.99m
            || decimal.Round(unit.InitialSecondsPerHex, 2) != unit.InitialSecondsPerHex)
            ModelState.AddModelError($"{prefix}.InitialSecondsPerHex", "Enter positive seconds per hex with at most two decimal places.");
        if (!unit.IsAir && !unit.IsGround && !unit.IsWater)
            ModelState.AddModelError($"{prefix}.IsAir", "Select at least one movement type.");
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
