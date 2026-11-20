using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StrikeSector.World.Domain.Simulation;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Simulation;

public sealed class DueEventProcessor : IDueEventProcessor
{
    private readonly WorldDbContext _db;
    private readonly ILogger<DueEventProcessor> _logger;

    public DueEventProcessor(WorldDbContext db, ILogger<DueEventProcessor> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var due = await _db.ScheduledEvents
            .Where(e => e.ProcessedAt == null && e.CompletesAt <= now)
            .OrderBy(e => e.CompletesAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var evt in due)
        {
            _logger.LogInformation("Processing {Kind} {Id} due at {CompletesAt}", evt.Kind, evt.Id, evt.CompletesAt);
            evt.ProcessedAt = now;
        }

        if (due.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);

        return due.Count;
    }
}
