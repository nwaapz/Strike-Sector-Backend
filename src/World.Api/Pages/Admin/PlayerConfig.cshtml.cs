using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Infrastructure.Economy;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class PlayerConfigModel : PageModel
{
    public const long MaxIconBytes = (long)(2.2 * 1024 * 1024);
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp"
    };

    private readonly WorldResourceDefinitionService _resources;
    private readonly IWebHostEnvironment _env;

    public PlayerConfigModel(WorldResourceDefinitionService resources, IWebHostEnvironment env)
    {
        _resources = resources;
        _env = env;
    }

    public IReadOnlyList<WorldResourceDefinition> Resources { get; private set; } = [];

    [BindProperty]
    public string? Name { get; set; }

    [BindProperty]
    public int InitialAmount { get; set; }

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Resources = await _resources.ListAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAddAsync(IFormFile? icon, CancellationToken cancellationToken)
    {
        if (!TryValidateIcon(icon, required: true, out var error))
        {
            Saved = false;
            Message = error;
            return RedirectToPage();
        }

        var id = Guid.NewGuid();
        string? path;
        try
        {
            path = await SaveIconAsync(id, icon!, cancellationToken);
        }
        catch (Exception)
        {
            Saved = false;
            Message = "Could not save the icon file.";
            return RedirectToPage();
        }

        var result = await _resources.AddAsync(Name, InitialAmount, path, id, cancellationToken);
        if (!result.Ok)
        {
            DeleteIconFile(path);
            Saved = false;
            Message = result.Error;
            return RedirectToPage();
        }

        Saved = true;
        Message = $"Added '{result.Resource!.Name}'.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync(
        Guid id,
        string? name,
        int initialAmount,
        IFormFile? icon,
        CancellationToken cancellationToken)
    {
        string? newPath = null;
        if (icon is { Length: > 0 })
        {
            if (!TryValidateIcon(icon, required: false, out var error))
            {
                Saved = false;
                Message = error;
                return RedirectToPage();
            }

            try
            {
                newPath = await SaveIconAsync(id, icon, cancellationToken);
            }
            catch (Exception)
            {
                Saved = false;
                Message = "Could not save the icon file.";
                return RedirectToPage();
            }
        }

        var result = await _resources.UpdateAsync(id, name, initialAmount, newPath, cancellationToken);
        if (!result.Ok)
        {
            if (newPath is not null)
                DeleteIconFile(newPath);
            Saved = false;
            Message = result.Error;
            return RedirectToPage();
        }

        if (newPath is not null &&
            !string.IsNullOrEmpty(result.OldIconPath) &&
            !string.Equals(result.OldIconPath, newPath, StringComparison.OrdinalIgnoreCase))
        {
            DeleteIconFile(result.OldIconPath);
        }

        Saved = true;
        Message = "Resource saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await _resources.DeleteAsync(id, cancellationToken);
        if (result.Ok)
            DeleteIconFile(result.IconPath);

        Saved = result.Ok;
        Message = result.Ok ? "Resource removed." : result.Error;
        return RedirectToPage();
    }

    private bool TryValidateIcon(IFormFile? icon, bool required, out string? error)
    {
        error = null;
        if (icon is null || icon.Length == 0)
        {
            if (required)
            {
                error = "An icon file is required.";
                return false;
            }

            return true;
        }

        if (icon.Length > MaxIconBytes)
        {
            error = "Icon must be 2.2 MB or smaller.";
            return false;
        }

        var ext = Path.GetExtension(icon.FileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
        {
            error = "Icon must be a PNG, JPG, or WebP file.";
            return false;
        }

        return true;
    }

    private async Task<string> SaveIconAsync(Guid id, IFormFile icon, CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(icon.FileName);
        if (string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase))
            ext = ".jpg";

        var relative = $"/uploads/resources/{id}{ext.ToLowerInvariant()}";
        var dir = Path.Combine(_env.WebRootPath, "uploads", "resources");
        Directory.CreateDirectory(dir);
        var fullPath = Path.Combine(dir, $"{id}{ext.ToLowerInvariant()}");
        await using var stream = System.IO.File.Create(fullPath);
        await icon.CopyToAsync(stream, cancellationToken);
        return relative;
    }

    private void DeleteIconFile(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return;

        var trimmed = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        if (!trimmed.StartsWith("uploads" + Path.DirectorySeparatorChar + "resources", StringComparison.OrdinalIgnoreCase))
            return;

        var fullPath = Path.Combine(_env.WebRootPath, trimmed);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);
    }
}
