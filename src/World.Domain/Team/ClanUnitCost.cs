namespace StrikeSector.World.Domain.Team;

public sealed class ClanUnitCost
{
    public string UnitId { get; set; } = string.Empty;
    public Guid ResourceDefinitionId { get; set; }
    public long Amount { get; set; }
}
