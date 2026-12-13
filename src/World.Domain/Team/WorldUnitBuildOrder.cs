namespace StrikeSector.World.Domain.Team;

public sealed class WorldUnitBuildOrder
{
    public string OrderId { get; set; } = string.Empty;
    public string PlayFabId { get; set; } = string.Empty;
    public string UnitId { get; set; } = string.Empty;
    public int AmountBuilt { get; set; }
    public long ReadyAmount { get; set; }
    public int Remaining { get; set; }
    public int SecondsPerUnit { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
