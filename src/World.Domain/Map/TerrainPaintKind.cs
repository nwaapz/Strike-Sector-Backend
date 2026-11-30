namespace StrikeSector.World.Domain.Map;

public enum TerrainPaintKind : byte
{
    Water = 0,
    Land = 1,
    Void = 2
}

public static class TerrainPaintKindNames
{
    public const string Water = "water";
    public const string Land = "land";
    public const string Void = "void";

    public static string ToJson(TerrainPaintKind kind) => kind switch
    {
        TerrainPaintKind.Land => Land,
        TerrainPaintKind.Void => Void,
        _ => Water
    };
}
