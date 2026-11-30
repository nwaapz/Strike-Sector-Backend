namespace StrikeSector.World.Domain.Map;

public sealed class WorldBounds
{
    public const int SingletonId = 1;
    public const int MaxAxisSpan = 512;
    public const int DefaultMin = -50;
    public const int DefaultMax = 50;
    public const float DefaultStretch = 1f;
    public const float MinStretch = 0.1f;
    public const float MaxStretch = 10f;

    public int Id { get; set; } = SingletonId;
    public int MinX { get; set; }
    public int MinY { get; set; }
    public int MaxX { get; set; }
    public int MaxY { get; set; }
    public float StretchX { get; set; } = DefaultStretch;
    public float StretchY { get; set; } = DefaultStretch;
    public string GeoId { get; set; } = WorldGeo.DefaultId;
    public bool InlandWater { get; set; } = true;
    public bool OutsideBlack { get; set; }

    public static WorldBounds Default() => new()
    {
        Id = SingletonId,
        MinX = DefaultMin,
        MinY = DefaultMin,
        MaxX = DefaultMax,
        MaxY = DefaultMax,
        StretchX = DefaultStretch,
        StretchY = DefaultStretch,
        GeoId = WorldGeo.DefaultId,
        InlandWater = true,
        OutsideBlack = false
    };

    public static bool TryValidate(
        int minX,
        int minY,
        int maxX,
        int maxY,
        float stretchX,
        float stretchY,
        out string? error)
    {
        if (maxX < minX || maxY < minY)
        {
            error = "Max must be greater than or equal to min on both axes.";
            return false;
        }

        if (maxX - minX > MaxAxisSpan || maxY - minY > MaxAxisSpan)
        {
            error = $"Each axis span cannot exceed {MaxAxisSpan}.";
            return false;
        }

        if (!IsStretchInRange(stretchX) || !IsStretchInRange(stretchY))
        {
            error = $"Stretch X and Y must be between {MinStretch} and {MaxStretch}.";
            return false;
        }

        error = null;
        return true;
    }

    public void Set(int minX, int minY, int maxX, int maxY, float stretchX, float stretchY)
    {
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
        StretchX = stretchX;
        StretchY = stretchY;
    }

    private static bool IsStretchInRange(float value) =>
        float.IsFinite(value) && value >= MinStretch && value <= MaxStretch;
}
