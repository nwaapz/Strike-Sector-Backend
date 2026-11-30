namespace StrikeSector.World.Domain.Map;

public sealed class WorldPlayer
{
    public string PlayFabId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
}
