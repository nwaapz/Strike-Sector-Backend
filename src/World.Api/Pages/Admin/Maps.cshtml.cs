using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class MapsModel : PageModel
{
    private readonly WorldMapCatalogService _maps;

    public MapsModel(WorldMapCatalogService maps)
    {
        _maps = maps;
    }

    public IReadOnlyList<WorldMap> Maps { get; private set; } = [];

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Maps = await _maps.ListAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostLoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await _maps.LoadAsync(id, cancellationToken);
        if (!result.Ok)
        {
            Saved = false;
            Message = result.Error;
            return RedirectToPage();
        }

        return RedirectToPage("/Admin/Map", new { name = result.Name });
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var removed = await _maps.DeleteAsync(id, cancellationToken);
        Saved = removed;
        Message = removed ? "Map deleted." : "Map was not found.";
        return RedirectToPage();
    }
}
