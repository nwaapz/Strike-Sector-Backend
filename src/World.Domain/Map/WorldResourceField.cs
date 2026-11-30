namespace StrikeSector.World.Domain.Map;

public sealed class WorldResourceField
{
    public int X { get; set; }
    public int Y { get; set; }
    public Guid ResourceDefinitionId { get; set; }
}
