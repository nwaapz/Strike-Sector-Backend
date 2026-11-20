namespace StrikeSector.World.Domain.Simulation;

/// <summary>
/// Time-based world action. The worker completes due rows; the API only enqueues them.
/// </summary>
public sealed class ScheduledEvent
{
    public Guid Id { get; set; }
    public ScheduledEventKind Kind { get; set; }
    public DateTimeOffset CompletesAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? SourceTileId { get; set; }
    public Guid? TargetTileId { get; set; }
    public string? PayloadJson { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
}
