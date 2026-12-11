using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Infrastructure.Economy;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class ServerConfigModel : PageModel
{
    private readonly WorldResourceDefinitionService _resources;

    public ServerConfigModel(WorldResourceDefinitionService resources)
    {
        _resources = resources;
    }

    public IReadOnlyList<WorldResourceDefinition> Resources { get; private set; } = [];

    [BindProperty]
    public List<ProductionRow> Rows { get; set; } = [];

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            Saved = false;
            Message = "Enter valid whole numbers for production settings.";
            return RedirectToPage();
        }
        var payload = Rows
            .Select(r => (r.Id, r.ProductionIntervalSeconds, r.ProductionAmountPerTick,
                r.ProductionMinimumAmountPerTick, r.ProductionMaximumAmountPerTick))
            .ToList();
        var result = await _resources.UpdateProductionAsync(payload, cancellationToken);
        Saved = result.Ok;
        Message = result.Ok ? "Production settings saved." : result.Error;
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var list = await _resources.ListAsync(cancellationToken);
        Resources = list;
        Rows = list.Select(r => new ProductionRow
        {
            Id = r.Id,
            ProductionIntervalSeconds = r.ProductionIntervalSeconds,
            ProductionAmountPerTick = r.ProductionAmountPerTick,
            ProductionMinimumAmountPerTick = r.ProductionMinimumAmountPerTick,
            ProductionMaximumAmountPerTick = r.ProductionMaximumAmountPerTick
        }).ToList();
    }

    public sealed class ProductionRow
    {
        public Guid Id { get; set; }
        public int ProductionIntervalSeconds { get; set; }
        public int ProductionAmountPerTick { get; set; }
        public int ProductionMinimumAmountPerTick { get; set; }
        public int ProductionMaximumAmountPerTick { get; set; }
    }
}
