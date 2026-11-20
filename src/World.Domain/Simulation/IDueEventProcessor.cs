namespace StrikeSector.World.Domain.Simulation;

public interface IDueEventProcessor
{
    Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
