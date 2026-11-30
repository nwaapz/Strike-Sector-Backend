using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StrikeSector.World.Infrastructure.Map;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class CountryDataModel(WorldDbContext db, CountryPlaceImporter importer, IHttpClientFactory clients) : PageModel
{
    private const string UkraineUrl = "https://download.geonames.org/export/dump/UA.zip";
    [BindProperty] public string Country { get; set; } = "ukraine";
    [BindProperty] public bool Settlements { get; set; } = true;
    [BindProperty] public int MaximumPlaces { get; set; } = 5000;
    public long? DownloadBytes { get; private set; }
    public int ImportedPlaces { get; private set; }
    public string? Message { get; private set; }
    public bool MigrationRequired { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        try { ImportedPlaces = await db.CountryPlaces.CountAsync(p => p.Country == Country, ct); }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            MigrationRequired = true;
            Message = "Country data is unavailable until migration 20261130150000_CountryPlaces is applied to this server's World database.";
        }
    }

    public async Task<IActionResult> OnPostEstimateAsync(CancellationToken ct)
    {
        await OnGetAsync(ct);
        if (MigrationRequired) return Page();
        try
        {
            using var response = await clients.CreateClient("CountryDownload").SendAsync(new HttpRequestMessage(HttpMethod.Head, UkraineUrl), ct);
            response.EnsureSuccessStatusCode();
            DownloadBytes = response.Content.Headers.ContentLength;
            Message = DownloadBytes is null ? "Source does not publish a download size." : $"Download size: {DownloadBytes.Value / 1024d / 1024d:N1} MiB. This contains populated places only.";
        }
        catch (HttpRequestException ex) { Message = $"Size check failed: {ex.Message}"; }
        return Page();
    }

    public async Task<IActionResult> OnPostImportAsync(CancellationToken ct)
    {
        if (Country != "ukraine" || !Settlements || MaximumPlaces < 1) return BadRequest("Select Ukraine places and a positive maximum.");
        await OnGetAsync(ct);
        if (MigrationRequired) return Page();
        var path = Path.Combine(Path.GetTempPath(), $"strike-sector-{Guid.NewGuid():N}.zip");
        try
        {
            using var response = await clients.CreateClient("CountryDownload").GetAsync(UkraineUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            await using (var output = System.IO.File.Create(path)) await response.Content.CopyToAsync(output, ct);
            var count = await importer.ImportAsync(Country, path, MaximumPlaces, ct);
            Message = $"Imported {count} settlements into PostgreSQL.";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
        { Message = $"Import failed: {ex.Message}"; }
        finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        await OnGetAsync(ct);
        return Page();
    }
}
