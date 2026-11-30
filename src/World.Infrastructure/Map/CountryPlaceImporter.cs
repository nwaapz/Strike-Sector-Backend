using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

public sealed class CountryPlaceImporter(WorldDbContext db)
{
    public async Task<int> ImportAsync(string country, string path, int maximumPlaces, CancellationToken ct)
    {
        var places = new List<(long Id, string Name, string Kind, double Lat, double Lon, long Population)>();
        using var archive = ZipFile.OpenRead(path);
        var countryCode = country.Equals("ukraine", StringComparison.OrdinalIgnoreCase) ? "UA" : country.ToUpperInvariant();
        var entry = archive.Entries.FirstOrDefault(e => e.Name.Equals($"{countryCode}.txt", StringComparison.OrdinalIgnoreCase))
            ?? archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("GeoNames archive did not contain a place data file.");
        using var reader = new StreamReader(entry.Open());
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            ct.ThrowIfCancellationRequested();
            var fields = line.Split('\t');
            if (fields.Length < 19 || fields[6] != "P") continue;
            if (!long.TryParse(fields[0], out var id) || !double.TryParse(fields[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lat) || !double.TryParse(fields[5], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lon)) continue;
            if (string.IsNullOrWhiteSpace(fields[1])) continue;
            _ = long.TryParse(fields[14], out var population);
            places.Add((id, fields[1], fields[7], lat, lon, population));
        }
        var selected = places.OrderByDescending(p => p.Population).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Lat).Take(Math.Max(0, maximumPlaces)).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Lat).ThenBy(p => p.Lon).ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.CountryPlaces.Where(p => p.Country == country).ExecuteDeleteAsync(ct);
        var counts = selected.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var place in selected)
        {
            var index = seen.TryGetValue(place.Name, out var prior) ? prior + 1 : 1; seen[place.Name] = index;
            var displayName = counts[place.Name] > 1 ? $"{place.Name} ({(char)('A' + index - 1)})" : place.Name;
            db.CountryPlaces.Add(new CountryPlace { Country = country, SourceId = place.Id, Name = displayName.Length > 160 ? displayName[..160] : displayName, Kind = place.Kind, Latitude = place.Lat, Longitude = place.Lon });
            if (seen.Count % 1000 == 0) { await db.SaveChangesAsync(ct); db.ChangeTracker.Clear(); }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return selected.Count;
    }
}
