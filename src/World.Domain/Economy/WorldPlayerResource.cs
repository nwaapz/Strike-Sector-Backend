namespace StrikeSector.World.Domain.Economy;

public sealed class WorldPlayerResource
{
    public string PlayFabId { get; set; } = string.Empty;
    public Guid ResourceDefinitionId { get; set; }
    public long Amount { get; set; }
}
