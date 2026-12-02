namespace StrikeSector.World.Domain.Map;

public sealed class WorldTravelSettings
{
    public int Id { get; set; } = 1;
    public int SecondsPerHex { get; set; } = 60;
}
