using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class PlayersModel : PageModel
{
    private readonly WorldPlayerService _players;

    public PlayersModel(WorldPlayerService players)
    {
        _players = players;
    }

    public IReadOnlyList<WorldPlayer> Players { get; private set; } = [];

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public bool Deleted { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string playFabId, CancellationToken cancellationToken)
    {
        var removed = await _players.DeleteAsync(playFabId, cancellationToken);
        Deleted = removed;
        Message = removed
            ? $"Deleted world data for {playFabId}. They will get a new spawn on next login."
            : $"No world player found for {playFabId}.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Players = await _players.ListAsync(cancellationToken);
    }
}
