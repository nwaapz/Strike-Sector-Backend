namespace StrikeSector.World.Domain.Map;

public sealed class WorldMapPaint
{
    public Guid MapId { get; set; }
    public WorldMap Map { get; set; } = null!;
    public int X { get; set; }
    public int Y { get; set; }
    public TerrainPaintKind Kind { get; set; }
}
