namespace StrikeSector.World.Domain.Map;

public sealed class WorldMap
{
    public const int MaxNameLength = 64;

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public int MinX { get; set; }
    public int MinY { get; set; }
    public int MaxX { get; set; }
    public int MaxY { get; set; }
    public float StretchX { get; set; } = WorldBounds.DefaultStretch;
    public float StretchY { get; set; } = WorldBounds.DefaultStretch;
    public string GeoId { get; set; } = WorldGeo.DefaultId;
    public bool InlandWater { get; set; } = true;
    public bool OutsideBlack { get; set; }
    public DateTimeOffset SavedAt { get; set; }
    public string? WorldState { get; set; }
    public List<WorldMapPaint> Paints { get; set; } = [];
    public List<WorldMapResourceField> ResourceFields { get; set; } = [];

    public static bool TryNormalizeName(string? name, out string display, out string normalized, out string? error)
    {
        display = (name ?? string.Empty).Trim();
        if (display.Length == 0)
        {
            normalized = string.Empty;
            error = "Map name is required.";
            return false;
        }

        if (display.Length > MaxNameLength)
        {
            normalized = string.Empty;
            error = $"Map name cannot exceed {MaxNameLength} characters.";
            return false;
        }

        normalized = display.ToUpperInvariant();
        error = null;
        return true;
    }
}
