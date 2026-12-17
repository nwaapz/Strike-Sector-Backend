using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Map;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class SettlementsModel(WorldDbContext db, WorldBoundsService boundsService,
    WorldTerrainPaintService paintService, IHttpClientFactory httpClientFactory,
    ILogger<SettlementsModel> logger) : PageModel
{
    [BindProperty] public int TargetCount { get; set; } = 100;
    [BindProperty] public int NeighbourRadius { get; set; } = 1;
    [BindProperty] public int BotHeadquarterInitialUnitCount { get; set; } = 10;
    [BindProperty] public string? Places { get; set; }
    public int Count { get; private set; }
    public int AvailableToBuild { get; private set; }
    public int AvailableRealPlaces { get; private set; }
    public int AvailableCities { get; private set; }
    public int AvailableTowns { get; private set; }
    public int AvailableVillages { get; private set; }
    public int AvailableHamlets { get; private set; }
    public int ImportedPlaceCount { get; private set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public int PageSize { get; set; } = 25;
    public int TotalPages { get; private set; }
    [TempData] public string? Status { get; set; }
    [TempData] public string? SpacingReport { get; set; }

    private void ReportSpacing(string message)
    {
        SpacingReport = $"{DateTimeOffset.UtcNow:u} — {message}";
        logger.LogInformation("Settlement spacing: {Report}", SpacingReport);
    }
    public IReadOnlyList<WorldSettlement> Settlements { get; private set; } = [];
    public IReadOnlyList<StrikeSector.World.Domain.Economy.WorldResourceDefinition> Resources { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        PageSize = Math.Clamp(PageSize, 10, 100);
        var total = await db.Settlements.CountAsync(ct);
        TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        PageNumber = Math.Clamp(PageNumber, 1, TotalPages);
        Settlements = await db.Settlements.AsNoTracking().Include(s => s.Production)
            .OrderBy(s => s.Name).Skip((PageNumber - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        Resources = await db.ResourceDefinitions.AsNoTracking().OrderBy(r => r.SortOrder).ToListAsync(ct);
        BotHeadquarterInitialUnitCount = (await db.GameSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == 1, ct))?.BotHeadquarterInitialUnitCount ?? 10;
        Count = total;
        AvailableToBuild = await CountAvailableAsync(ct);
        ImportedPlaceCount = await db.CountryPlaces.CountAsync(p => p.Country == "ukraine", ct);
    }

    public async Task<IActionResult> OnPostBotHqInitialUnitsAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid || BotHeadquarterInitialUnitCount < 0 || BotHeadquarterInitialUnitCount > 100000)
            return BadRequest("Bot HQ initial units must be between 0 and 100000.");

        var settings = await db.GameSettings.FindAsync([1], ct);
        if (settings is null)
        {
            settings = new WorldGameSettings();
            db.GameSettings.Add(settings);
        }
        settings.BotHeadquarterInitialUnitCount = BotHeadquarterInitialUnitCount;
        await db.SaveChangesAsync(ct);
        Status = "Bot HQ initial unit count saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostClearAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize with generation, player assignment, and production ticks.
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        if (await db.Settlements.AnyAsync(s => s.OwnerPlayFabId != null, ct))
        {
            Status = "Cannot clear settlements while players own them. Remove their assignments through Players first, then try again.";
            return RedirectToPage();
        }

        // Production rows cascade from settlements; CountryPlaces is the retained source catalog.
        var removed = await db.Settlements.ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        Status = $"Cleared {removed} settlements and their production settings. Imported location data is preserved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEnforceSpacingAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid || NeighbourRadius < 1)
        {
            Status = "Neighbour radius must be at least 1 hex.";
            var errors = string.Join("; ", ModelState.Where(p => p.Value?.Errors.Count > 0)
                .Select(p => $"{p.Key}: invalid value"));
            ReportSpacing($"REJECTED. Radius: {NeighbourRadius}. No changes made. {Status} {errors}");
            return RedirectToPage();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var settlements = await db.Settlements.ToListAsync(ct);
        if (settlements.Any(s => s.OwnerPlayFabId != null))
        {
            Status = "Cannot enforce settlement spacing while players own settlements. Remove their assignments through Players first, then try again.";
            ReportSpacing($"BLOCKED. Radius: {NeighbourRadius}. Before: {settlements.Count}. Removed: 0. After: {settlements.Count}. Player-owned cities: {settlements.Count(s => s.OwnerPlayFabId != null)}. {Status}");
            return RedirectToPage();
        }

        // Shuffle so the server randomly decides which settlement survives each conflict.
        for (var i = settlements.Count - 1; i > 0; i--)
        {
            var swapIndex = Random.Shared.Next(i + 1);
            (settlements[i], settlements[swapIndex]) = (settlements[swapIndex], settlements[i]);
        }

        var kept = new List<WorldSettlement>(settlements.Count);
        var removed = new List<WorldSettlement>();
        foreach (var settlement in settlements)
        {
            if (kept.Any(other => WorldTerrain.HexDistance(
                    settlement.X, settlement.Y, other.X, other.Y) <= NeighbourRadius))
            {
                removed.Add(settlement);
            }
            else
            {
                kept.Add(settlement);
            }
        }

        db.Settlements.RemoveRange(removed);
        await db.SaveChangesAsync(ct);
        // Verify the stored rows, rather than reporting only the planned survivor list.
        var remaining = await db.Settlements.AsNoTracking().ToListAsync(ct);
        long conflicts = 0;
        for (var i = 0; i < remaining.Count; i++)
        for (var j = i + 1; j < remaining.Count; j++)
            if (WorldTerrain.HexDistance(remaining[i].X, remaining[i].Y,
                    remaining[j].X, remaining[j].Y) <= NeighbourRadius)
                conflicts++;
        await transaction.CommitAsync(ct);
        ReportSpacing($"COMPLETED. Radius: {NeighbourRadius}. Before: {settlements.Count}. Removed: {settlements.Count - remaining.Count}. After (database): {remaining.Count}. Remaining conflicting pairs: {conflicts}. "
            + "World Builder should show the same city count after its next refresh. "
            + "Removed sample: " + (removed.Count == 0 ? "none" : string.Join(", ", removed.Take(10).Select(s => $"{s.Name} ({s.X},{s.Y})"))));
        Status = $"Removed {removed.Count} settlements and kept {kept.Count}. Remaining settlements are more than {NeighbourRadius} hexes apart.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostGenerateAsync(CancellationToken ct)
    {
        var result = await GenerateFromOpenStreetMapAsync(ct);
        Status = result.Message;
        if (!result.Ok)
        {
            await OnGetAsync(ct);
            ModelState.AddModelError(string.Empty, result.Message);
            return Page();
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostGenerateImportedAsync(CancellationToken ct)
    {
        var result = await GenerateFromImportedPlacesAsync(ct);
        if (!result.Ok) ModelState.AddModelError(string.Empty, result.Message);
        else Status = result.Message;
        await OnGetAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostCheckAvailabilityAsync(CancellationToken ct)
    {
        var result = await QueryOpenStreetMapAsync(ct);
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await OnGetAsync(ct);
            return Page();
        }
        AvailableCities = result.Places.Count(p => p.Kind == "city");
        AvailableTowns = result.Places.Count(p => p.Kind == "town");
        AvailableVillages = result.Places.Count(p => p.Kind == "village");
        AvailableHamlets = result.Places.Count(p => p.Kind == "hamlet");
        AvailableRealPlaces = result.Places.Count;
        AvailableToBuild = await CountAvailableAsync(ct);
        Status = $"OpenStreetMap found {AvailableRealPlaces} real places. Cities {AvailableCities}, towns {AvailableTowns}, villages {AvailableVillages}, hamlets {AvailableHamlets}. Free land slots {AvailableToBuild}.";
        return Page();
    }

    public async Task<IActionResult> OnPostRateAsync(Guid settlementId, Guid resourceId,
        int amount, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var settlement = await db.Settlements.Include(s => s.Production)
            .SingleOrDefaultAsync(s => s.Id == settlementId, ct);
        var resource = await db.ResourceDefinitions.AsNoTracking().SingleOrDefaultAsync(r => r.Id == resourceId, ct);
        if (!ModelState.IsValid || amount < 0 || settlement is null
            || settlement.OwnerPlayFabId is not null
            || resource is null)
            return BadRequest("Choose a bot settlement, a valid resource and a nonnegative amount.");

        var rate = settlement.Production.SingleOrDefault(p => p.ResourceDefinitionId == resourceId);
        if (rate is null)
        {
            rate = new WorldSettlementProduction { SettlementId = settlement.Id, ResourceDefinitionId = resourceId };
            db.SettlementProduction.Add(rate);
        }
        rate.AmountPerTick = amount;
        rate.IntervalSeconds = Math.Max(1, resource.ProductionIntervalSeconds);
        rate.CreditedThrough = null;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRandomizeBotProductionAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var resources = await db.ResourceDefinitions.AsNoTracking().ToListAsync(ct);
        var bots = await db.Settlements.Where(s => s.OwnerPlayFabId == null)
            .Include(s => s.Production).ToListAsync(ct);

        foreach (var settlement in bots)
        {
            foreach (var resource in resources)
            {
                var rate = settlement.Production.SingleOrDefault(p => p.ResourceDefinitionId == resource.Id);
                if (rate is null)
                {
                    rate = new WorldSettlementProduction
                    {
                        SettlementId = settlement.Id,
                        ResourceDefinitionId = resource.Id,
                        IntervalSeconds = Math.Max(1, resource.ProductionIntervalSeconds)
                    };
                    settlement.Production.Add(rate);
                    db.SettlementProduction.Add(rate);
                }

                rate.AmountPerTick = (int)Random.Shared.NextInt64(
                    resource.ProductionMinimumAmountPerTick,
                    (long)resource.ProductionMaximumAmountPerTick + 1);
                rate.IntervalSeconds = Math.Max(1, resource.ProductionIntervalSeconds);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        Status = $"Randomized production for {bots.Count} bot settlements using each resource's configured range.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var existing = await db.Settlements.AsNoTracking().ToListAsync(ct);
        Count = existing.Count;
        if (!ModelState.IsValid || TargetCount <= Count || string.IsNullOrWhiteSpace(Places))
            return Error("Enter a target greater than the current settlement count and at least one place.");

        var places = new List<(string Name, float Lat, float Lon)>();
        foreach (var line in Places.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 3 || parts[0].Length is 0 or > 100
                || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
                || !float.IsFinite(lat) || !float.IsFinite(lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180)
                return Error("Use name, latitude, longitude on each line, with decimal points.");
            places.Add((parts[0], lat, lon));
        }
        if (places.Count == 0)
            return Error("Enter at least one place.");

        var bounds = await boundsService.GetAsync(ct);
        var paint = await paintService.GetMapAsync(ct);
        var occupied = existing.Select(s => (s.X, s.Y)).ToHashSet();
        foreach (var point in await db.Players.Select(p => new { p.X, p.Y }).ToListAsync(ct))
            occupied.Add((point.X, point.Y));
        var cells = new List<(int X, int Y, float Lon, float Lat)>();
        for (var y = (long)bounds.MinY; y <= bounds.MaxY; y++)
        for (var x = (long)bounds.MinX; x <= bounds.MaxX; x++)
        {
            if (occupied.Contains(((int)x, (int)y)) || !WorldTerrain.IsLand((int)x, (int)y, bounds, paint))
                continue;
            WorldTerrain.ToLonLat((int)x, (int)y, bounds, out var lon, out var lat);
            cells.Add(((int)x, (int)y, lon, lat));
        }
        var needed = TargetCount - Count;
        if (needed > cells.Count)
            return Error($"The map can hold at most {Count + cells.Count} settlements.");

        var rates = await db.ResourceDefinitions.AsNoTracking().ToListAsync(ct);
        var names = existing.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // First place all supplied communities, then use districts to fill the target.
        for (var i = 0; i < needed; i++)
        {
            var place = places[i % places.Count];
            var cell = cells.MinBy(c => Distance(c.Lon, c.Lat, place.Lon, place.Lat));
            cells.Remove(cell);
            var name = place.Name;
            if (!names.Add(name))
            {
                var northSouth = cell.Lat >= place.Lat ? "North" : "South";
                var eastWest = cell.Lon >= place.Lon ? "East" : "West";
                name = $"{northSouth}{eastWest.ToLowerInvariant()} {place.Name} ({cell.X},{cell.Y})";
                names.Add(name);
            }
            var settlement = new WorldSettlement { Id = Guid.NewGuid(), Name = name, X = cell.X, Y = cell.Y };
            foreach (var rate in rates)
            {
                var amount = rate.ProductionAmountPerTick;
                settlement.Production.Add(new WorldSettlementProduction
                {
                    ResourceDefinitionId = rate.Id,
                    IntervalSeconds = Math.Max(1, rate.ProductionIntervalSeconds),
                    AmountPerTick = amount
                });
            }
            db.Settlements.Add(settlement);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return RedirectToPage();
    }

    private IActionResult Error(string message)
    {
        ModelState.AddModelError(string.Empty, message);
        return Page();
    }

    private async Task<int> CountAvailableAsync(CancellationToken ct)
    {
        var bounds = await boundsService.GetAsync(ct);
        var paint = await paintService.GetMapAsync(ct);
        var occupied = (await db.Settlements.AsNoTracking().Select(s => new { s.X, s.Y }).ToListAsync(ct))
            .Select(s => (s.X, s.Y)).ToHashSet();
        foreach (var point in await db.Players.AsNoTracking().Select(p => new { p.X, p.Y }).ToListAsync(ct))
            occupied.Add((point.X, point.Y));
        var count = 0;
        for (var y = bounds.MinY; y <= bounds.MaxY; y++)
        for (var x = bounds.MinX; x <= bounds.MaxX; x++)
            if (!occupied.Contains((x, y)) && WorldTerrain.IsLand(x, y, bounds, paint)) count++;
        return count;
    }

    private async Task<(bool Ok, string Message)> GenerateFromOpenStreetMapAsync(CancellationToken ct)
    {
        if (TargetCount < 1) return (false, "Target count must be at least 1.");
        var bounds = await boundsService.GetAsync(ct);
        var paint = await paintService.GetMapAsync(ct);
        WorldTerrain.ToLonLat(bounds.MinX, bounds.MinY, bounds, out var lonA, out var latA);
        WorldTerrain.ToLonLat(bounds.MaxX, bounds.MaxY, bounds, out var lonB, out var latB);
        var south = Math.Min(latA, latB); var north = Math.Max(latA, latB);
        var west = Math.Min(lonA, lonB); var east = Math.Max(lonA, lonB);
        var query = $"[out:json][timeout:25];(node[place~\"^(city|town|village|hamlet)$\"]({south.ToString(CultureInfo.InvariantCulture)},{west.ToString(CultureInfo.InvariantCulture)},{north.ToString(CultureInfo.InvariantCulture)},{east.ToString(CultureInfo.InvariantCulture)}););out body;";
        using var response = await httpClientFactory.CreateClient("GeoPlaces").PostAsync("api/interpreter", new StringContent(query), ct);
        if (!response.IsSuccessStatusCode) return (false, $"OpenStreetMap request failed with HTTP {(int)response.StatusCode}.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
        var places = json.RootElement.GetProperty("elements").EnumerateArray()
            .Select(e => (Name: e.GetProperty("tags").TryGetProperty("name", out var n) ? n.GetString() : null,
                Lat: e.GetProperty("lat").GetSingle(), Lon: e.GetProperty("lon").GetSingle()))
            .Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var existing = await db.Settlements.ToListAsync(ct);
        var needed = TargetCount - existing.Count;
        if (needed <= 0) return (false, $"The world already has {existing.Count} settlements.");
        var occupied = existing.Select(s => (s.X, s.Y)).ToHashSet();
        var cells = new List<(int X, int Y, float Lon, float Lat)>();
        for (var y = bounds.MinY; y <= bounds.MaxY; y++) for (var x = bounds.MinX; x <= bounds.MaxX; x++)
        { if (occupied.Contains((x, y)) || !WorldTerrain.IsLand(x, y, bounds, paint)) continue; WorldTerrain.ToLonLat(x, y, bounds, out var lon, out var lat); cells.Add((x, y, lon, lat)); }
        if (needed > cells.Count || places.Count == 0) return (false, $"Available to build {Math.Min(cells.Count, places.Count)} settlements from {places.Count} mapped places.");
        var names = existing.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rates = await db.ResourceDefinitions.AsNoTracking()
            .ToListAsync(ct);
        foreach (var place in places.OrderBy(p => p.Name))
        {
            if (needed == 0) break;
            var cell = cells.MinBy(c => Distance(c.Lon, c.Lat, place.Lon, place.Lat));
            if (cell == default) break;
            cells.Remove(cell);
            var name = place.Name!;
            if (!names.Add(name))
                name = $"{name} ({cell.X},{cell.Y})";
            names.Add(name);
            var settlement = new WorldSettlement { Id = Guid.NewGuid(), Name = name, X = cell.X, Y = cell.Y };
            foreach (var resource in rates)
                settlement.Production.Add(new WorldSettlementProduction
                {
                    ResourceDefinitionId = resource.Id,
                    AmountPerTick = resource.ProductionAmountPerTick,
                    IntervalSeconds = Math.Max(1, resource.ProductionIntervalSeconds)
                });
            db.Settlements.Add(settlement);
            needed--;
        }
        if (needed > 0)
            return (false, $"Only {TargetCount - existing.Count - needed} new settlements could be mapped. Available land slots: {cells.Count}.");
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return (true, $"Generated settlements from OpenStreetMap. Target {TargetCount}, available land slots {cells.Count + existing.Count}.");
    }

    private async Task<(bool Ok, string Message)> GenerateFromImportedPlacesAsync(CancellationToken ct)
    {
        if (TargetCount < 1) return (false, "Target count must be at least 1.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var existing = await db.Settlements.ToListAsync(ct);
        var needed = TargetCount - existing.Count;
        if (needed <= 0) return (false, $"The world already has {existing.Count} settlements.");
        var places = await db.CountryPlaces.AsNoTracking().Where(p => p.Country == "ukraine")
            .OrderBy(p => p.Name).ThenBy(p => p.Latitude).ToListAsync(ct);
        if (places.Count == 0) return (false, "No imported places are available. Import country data first.");
        if (needed > places.Count) return (false, $"Only {places.Count} imported places are available.");
        var bounds = await boundsService.GetAsync(ct);
        var paint = await paintService.GetMapAsync(ct);
        var occupied = existing.Select(s => (s.X, s.Y)).ToHashSet();
        foreach (var point in await db.Players.AsNoTracking().Select(p => new { p.X, p.Y }).ToListAsync(ct)) occupied.Add((point.X, point.Y));
        var cells = new List<(int X, int Y, float Lon, float Lat)>();
        for (var y = bounds.MinY; y <= bounds.MaxY; y++) for (var x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            if (occupied.Contains((x, y)) || !WorldTerrain.IsLand(x, y, bounds, paint)) continue;
            WorldTerrain.ToLonLat(x, y, bounds, out var lon, out var lat); cells.Add((x, y, lon, lat));
        }
        if (needed > cells.Count) return (false, $"The map has only {cells.Count} free land slots.");
        var rates = await db.ResourceDefinitions.AsNoTracking().ToListAsync(ct);
        var sourceIndex = 0;
        while (needed-- > 0 && places.Count > 0)
        {
            var place = places[sourceIndex++ % places.Count];
            var cell = cells.MinBy(c => Distance(c.Lon, c.Lat, (float)place.Longitude, (float)place.Latitude));
            cells.Remove(cell);
            var settlement = new WorldSettlement { Id = Guid.NewGuid(), Name = place.Name, X = cell.X, Y = cell.Y };
            foreach (var resource in rates) settlement.Production.Add(new WorldSettlementProduction { ResourceDefinitionId = resource.Id, AmountPerTick = resource.ProductionAmountPerTick, IntervalSeconds = Math.Max(1, resource.ProductionIntervalSeconds) });
            db.Settlements.Add(settlement);
        }
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return (true, $"Generated {TargetCount - existing.Count} settlements from imported Ukrainian places.");
    }

    private async Task<(bool Ok, string Message, List<(string Kind, string Name, float Lat, float Lon)> Places)> QueryOpenStreetMapAsync(CancellationToken ct)
    {
        var bounds = await boundsService.GetAsync(ct);
        WorldTerrain.ToLonLat(bounds.MinX, bounds.MinY, bounds, out var lonA, out var latA);
        WorldTerrain.ToLonLat(bounds.MaxX, bounds.MaxY, bounds, out var lonB, out var latB);
        var query = $"[out:json][timeout:15];node[place~\"^(city|town|village|hamlet)$\"]({Math.Min(latA,latB).ToString(CultureInfo.InvariantCulture)},{Math.Min(lonA,lonB).ToString(CultureInfo.InvariantCulture)},{Math.Max(latA,latB).ToString(CultureInfo.InvariantCulture)},{Math.Max(lonA,lonB).ToString(CultureInfo.InvariantCulture)});out tags;";
        try
        {
            var client = httpClientFactory.CreateClient("GeoPlaces");
            var endpoints = new[]
            {
                "https://overpass-api.de/api/interpreter",
                "https://overpass.kumi.systems/api/interpreter",
                "https://overpass.private.coffee/api/interpreter"
            };
            HttpResponseMessage? response = null;
            foreach (var endpoint in endpoints)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(query)
                };
                var candidate = await client.SendAsync(request, ct);
                if (candidate.IsSuccessStatusCode)
                {
                    response = candidate;
                    break;
                }
                candidate.Dispose();
            }
            if (response is null)
                return (false, "All OpenStreetMap Overpass servers returned an error. Try again shortly or use manual place coordinates.", []);
            using (response)
            {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
            var places = json.RootElement.GetProperty("elements").EnumerateArray().Select(e =>
            {
                var tags = e.GetProperty("tags");
                return (Kind: tags.GetProperty("place").GetString() ?? "", Name: tags.TryGetProperty("name", out var n) ? n.GetString() : null, Lat: e.GetProperty("lat").GetSingle(), Lon: e.GetProperty("lon").GetSingle());
            }).Where(p => !string.IsNullOrWhiteSpace(p.Name)).Select(p => (p.Kind, p.Name!, p.Lat, p.Lon)).ToList();
            return (true, string.Empty, places);
            }
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return (false, "OpenStreetMap took too long to respond. Try a smaller map area or try again.", []);
        }
        catch (TimeoutException)
        {
            return (false, "OpenStreetMap took too long to respond. Try a smaller map area or try again.", []);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"Could not reach OpenStreetMap: {ex.Message}", []);
        }
    }

    private static float Distance(float lon, float lat, float targetLon, float targetLat)
    {
        var x = (lon - targetLon) * MathF.Cos(targetLat * MathF.PI / 180);
        var y = lat - targetLat;
        return x * x + y * y;
    }
}
