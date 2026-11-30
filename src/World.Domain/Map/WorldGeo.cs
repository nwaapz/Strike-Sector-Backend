namespace StrikeSector.World.Domain.Map;

public static class WorldGeo
{
    public const string Eurasia = "eurasia";
    public const string Ukraine = "ukraine";
    public const string DefaultId = Eurasia;
    public const int MaxIdLength = 32;

    public static readonly (string Id, string Label)[] Options =
    [
        (Eurasia, "Eurasia"),
        (Ukraine, "Ukraine")
    ];

    public static string Normalize(string? geoId)
    {
        if (string.Equals(geoId, Ukraine, StringComparison.OrdinalIgnoreCase))
            return Ukraine;
        return Eurasia;
    }
}
