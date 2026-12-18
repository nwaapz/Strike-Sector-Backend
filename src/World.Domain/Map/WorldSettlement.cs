namespace StrikeSector.World.Domain.Map;

public sealed class WorldSettlement
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public string? OwnerPlayFabId { get; set; }
    public int? DefenderCount { get; set; }
    public DateTimeOffset? ProductionStartedAt { get; set; }
    public List<WorldSettlementProduction> Production { get; set; } = [];
}

public sealed class WorldSettlementProduction
{
    public Guid SettlementId { get; set; }
    public Guid ResourceDefinitionId { get; set; }
    public int AmountPerTick { get; set; }
    // Kept for saved-map/database compatibility. Runtime timing comes from the resource definition.
    public int IntervalSeconds { get; set; }
    public DateTimeOffset? CreditedThrough { get; set; }
}
