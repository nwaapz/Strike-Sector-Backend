using Microsoft.AspNetCore.SignalR;
using StrikeSector.World.Api.Hubs;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Team;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Api.Hosted;

// Single API-process simulation. Preview tokens bind the authenticated owner to
// an immutable server route; clients cannot submit positions or movement timing.
public sealed class ArmyMovementService : BackgroundService
{
    private readonly IHubContext<MapHub> hub;
    private readonly string statePath;
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<ArmyMovementService> logger;
    private static readonly System.Text.Json.JsonSerializerOptions json = new() { IncludeFields = true };
    public ArmyMovementService(IHubContext<MapHub> hub, IWebHostEnvironment environment, IConfiguration configuration,
        IServiceScopeFactory scopes, ILogger<ArmyMovementService> logger)
    {
        this.hub = hub;
        this.scopes = scopes;
        this.logger = logger;
        statePath = Path.GetFullPath(configuration["Armies:StatePath"] ??
            Path.Combine(environment.ContentRootPath, "App_Data", "armies.json"));
        if (File.Exists(statePath))
        {
            var saved = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Plan>>(File.ReadAllText(statePath), json);
            if (saved != null) foreach (var pair in saved) plans.Add(pair.Key, pair.Value);
            nextId = plans.Values.Select(p => p.Id).DefaultIfEmpty().Max();
        }
    }
    private readonly object gate = new();
    private readonly SemaphoreSlim publishGate = new(1, 1);
    private readonly Dictionary<string, Plan> plans = new();
    private long nextId;
    private sealed record Plan(string Owner, int[] Path, double StepSeconds, DateTimeOffset Expires)
    {
        public string Deck = "";
        public long Id;
        public DateTimeOffset? Started;
        public DateTimeOffset? Returning;
        public DateTimeOffset? Returned;
        public bool ReserveReleased;
    }
    public string Preview(string owner, int[] path, double stepSeconds, string deck = "")
    {
        lock (gate)
        {
            Prune();
            if (plans.Values.Count(p => p.Owner == owner && !p.Returned.HasValue &&
                (!p.Started.HasValue || !Sample(p, DateTimeOffset.UtcNow).A)) >= 64)
                throw new InvalidOperationException("Too many pending or active armies.");
            string token = Guid.NewGuid().ToString("N");
            plans.Add(token, new(owner, path, stepSeconds, DateTimeOffset.UtcNow.AddMinutes(5)) { Deck = deck });
            return token;
        }
    }
    public string GetDeck(string owner, string token)
    {
        lock (gate)
        {
            if (!plans.TryGetValue(token, out var plan) || plan.Owner != owner)
                throw new InvalidOperationException("Preview again before attacking.");
            if (!plan.Started.HasValue && plan.Expires < DateTimeOffset.UtcNow)
                throw new InvalidOperationException("Attack preview expired.");
            return plan.Deck;
        }
    }

    public string GetArrivedAssaultToken(string owner, long armyId, int targetX, int targetY)
    {
        lock (gate)
        {
            var pair = plans.SingleOrDefault(p => p.Value.Owner == owner && p.Value.Id == armyId &&
                p.Value.Started.HasValue && !p.Value.Returning.HasValue && !p.Value.Returned.HasValue);
            if (pair.Value is null || pair.Value.Path[^2] != targetX || pair.Value.Path[^1] != targetY ||
                !Sample(pair.Value, DateTimeOffset.UtcNow).A)
                throw new InvalidOperationException("The attacking army has not arrived at this city.");
            return pair.Key;
        }
    }

    public (int X, int Y) GetArrivedTarget(string owner, long armyId)
    {
        lock (gate)
        {
            var plan = plans.Values.SingleOrDefault(p => p.Owner == owner && p.Id == armyId &&
                p.Started.HasValue && !p.Returning.HasValue && !p.Returned.HasValue);
            if (plan is null || !Sample(plan, DateTimeOffset.UtcNow).A)
                throw new InvalidOperationException("The attacking army has not arrived at its target.");
            return (plan.Path[^2], plan.Path[^1]);
        }
    }
    public long Launch(string owner, string token)
    {
        lock (gate)
        {
            if (!plans.TryGetValue(token, out var plan) || plan.Owner != owner)
                throw new InvalidOperationException("Preview again before attacking.");
            if (plan.Started.HasValue) return plan.Id; // Idempotent retry.
            if (plan.Expires < DateTimeOffset.UtcNow)
                throw new InvalidOperationException("Attack preview expired.");
            plan.Id = ++nextId;
            plan.Started = DateTimeOffset.UtcNow;
            try { Save(); }
            catch { plan.Started = null; plan.Id = 0; throw; }
            return plan.Id;
        }
    }
    public async Task<long> LaunchAndPublishAsync(string owner, string token)
    {
        // Serialize with ticks so no progressed sample can precede the spawn.
        await publishGate.WaitAsync();
        try
        {
            Frame frame;
            long id;
            lock (gate)
            {
                bool retry = plans.TryGetValue(token, out var existing) && existing.Started.HasValue;
                id = Launch(owner, token);
                var plan = plans[token];
                var time = retry ? DateTimeOffset.UtcNow : plan.Started!.Value;
                frame = new(time.ToUnixTimeMilliseconds(), [Sample(plan, time) with { R = plan.Path }]);
            }
            await hub.Clients.Group(Group(owner)).SendAsync("ArmyFrame", frame);
            return id;
        }
        finally { publishGate.Release(); }
    }
    public static string Group(string owner) => "armies:" + owner;
    public async Task ReturnAndPublishAsync(string owner, long id)
    {
        await publishGate.WaitAsync();
        try
        {
            Frame frame;
            lock (gate)
            {
                Return(owner, id);
                var plan = plans.Values.Single(p => p.Owner == owner && p.Id == id);
                var now = plan.Returning!.Value;
                frame = new(now.ToUnixTimeMilliseconds(), [Sample(plan, now) with { R = plan.Path }]);
            }
            await hub.Clients.Group(Group(owner)).SendAsync("ArmyFrame", frame);
        }
        finally { publishGate.Release(); }
    }
    public void Return(string owner, long id)
    {
        lock (gate)
        {
            var plan = plans.Values.SingleOrDefault(p => p.Owner == owner && p.Id == id && p.Started.HasValue);
            if (plan is null) throw new InvalidOperationException("Army not found.");
            if (plan.Returned.HasValue || plan.Returning.HasValue)
                throw new InvalidOperationException("Army is already returning or has returned.");
            var now = DateTimeOffset.UtcNow;
            if (!Sample(plan, now).A) throw new InvalidOperationException("Army has not reached its target.");
            plan.Returning = now;
            try { Save(); }
            catch { plan.Returning = null; throw; }
        }
    }
    public object[] History(string owner)
    {
        lock (gate) return plans.Values.Where(p => p.Owner == owner && p.Started.HasValue)
            .Select(p => (object)new { id = p.Id, launchedAt = p.Started, fromX = p.Path[0], fromY = p.Path[1],
                targetX = p.Path[^2], targetY = p.Path[^1], deck = p.Deck,
                returnedAt = p.Returned }).ToArray();
    }
    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
        string temporary = statePath + ".tmp";
        File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(
            plans.Where(p => p.Value.Started.HasValue).ToDictionary(p => p.Key, p => p.Value), json));
        File.Move(temporary, statePath, true);
    }
    public record Position(long I, float X, float Y, bool A)
    {
        public int[]? R { get; init; }
        public bool B { get; init; }
        public bool D { get; init; }
    }
    public record Frame(long T, Position[] P);
    public Frame Snapshot(string owner)
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            return new(now.ToUnixTimeMilliseconds(), plans.Values
                .Where(p => p.Owner == owner && p.Started.HasValue && !p.Returned.HasValue)
                .Select(p => Sample(p, now) with { R = p.Path }).ToArray());
        }
    }
    private Frame SnapshotLocked(string owner, DateTimeOffset now) => new(now.ToUnixTimeMilliseconds(),
        plans.Values.Where(p => p.Owner == owner && p.Started.HasValue && !p.Returned.HasValue)
            .Select(p => Sample(p, now)).ToArray());
    private static Position Sample(Plan p, DateTimeOffset now)
    {
        int last = p.Path.Length / 2 - 1;
        bool returning = p.Returning.HasValue;
        double progress = returning
            ? Math.Clamp(last - (now - p.Returning!.Value).TotalSeconds / p.StepSeconds, 0, last)
            : Math.Clamp((now - p.Started!.Value).TotalSeconds / p.StepSeconds, 0, last);
        int from = (int)progress, to = Math.Min(from + 1, last);
        float fraction = (float)(progress - from);
        float x0 = p.Path[from * 2], x1 = p.Path[to * 2];
        float y0 = p.Path[from * 2 + 1] + .5f * (p.Path[from * 2] & 1);
        float y1 = p.Path[to * 2 + 1] + .5f * (p.Path[to * 2] & 1);
        return new(p.Id, MathF.Round(x0 + (x1 - x0) * fraction, 4),
            MathF.Round(y0 + (y1 - y0) * fraction, 4), !returning && progress >= last)
            { B = returning, D = returning && progress <= 0 };
    }
    private void Prune()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in plans.Where(pair => !pair.Value.Started.HasValue && pair.Value.Expires < now)
                     .Select(pair => pair.Key).ToArray()) plans.Remove(key);
    }

    // Removing the reservation and crediting the inventory in one transaction
    // makes recovery safe if the process stops before the movement file is saved.
    private async Task ReleaseReserveAsync(string token, string owner, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorldDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await WorldResourceProductionProcessor.LockWorldAsync(db, ct);
        var reservations = await db.ArmyUnitReservations
            .Where(r => r.Token == token && r.PlayFabId == owner).ToListAsync(ct);
        var updates = new List<(string Unit, long Amount)>();
        foreach (var reservation in reservations)
        {
            if (reservation.Amount > 0)
            {
                var stock = await db.PlayerUnits.SingleOrDefaultAsync(
                    u => u.PlayFabId == owner && u.UnitId == reservation.UnitId, ct);
                if (stock is null)
                {
                    stock = new WorldPlayerUnit { PlayFabId = owner, UnitId = reservation.UnitId };
                    db.PlayerUnits.Add(stock);
                }
                stock.Amount = checked(stock.Amount + reservation.Amount);
                updates.Add((stock.UnitId, stock.Amount));
            }
            db.ArmyUnitReservations.Remove(reservation);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        foreach (var update in updates)
        {
            try
            {
                await hub.Clients.User(owner).SendAsync("UnitReserveChanged",
                    new { unitId = update.Unit, readyAmount = update.Amount }, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not notify {Owner} of returned units", owner);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        var completed = new HashSet<long>();
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await publishGate.WaitAsync(stoppingToken);
            try
            {
            (string Token, string Owner, long Id)[] due;
            lock (gate)
            {
                var now = DateTimeOffset.UtcNow;
                due = plans.Where(pair => !pair.Value.ReserveReleased &&
                    (pair.Value.Returned.HasValue ||
                     (pair.Value.Returning.HasValue && Sample(pair.Value, now).D)))
                    .Select(pair => (pair.Key, pair.Value.Owner, pair.Value.Id)).ToArray();
            }
            List<(string Owner, Frame Frame)> frames = new();
            foreach (var item in due)
            {
                try
                {
                    await ReleaseReserveAsync(item.Token, item.Owner, stoppingToken);
                    lock (gate)
                    {
                        var plan = plans[item.Token];
                        bool wasReturned = plan.Returned.HasValue;
                        var previousReturn = plan.Returned;
                        plan.Returned ??= DateTimeOffset.UtcNow;
                        plan.ReserveReleased = true;
                        try { Save(); }
                        catch
                        {
                            plan.Returned = previousReturn;
                            plan.ReserveReleased = false;
                            throw;
                        }
                        if (!wasReturned)
                            frames.Add((plan.Owner, new Frame(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                                [Sample(plan, DateTimeOffset.UtcNow)])));
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Could not complete army return {ArmyId}; retrying", item.Id);
                }
            }
            lock (gate)
            {
                Prune();
                foreach (string owner in plans.Values.Where(p => p.Started.HasValue && !p.Returned.HasValue).Select(p => p.Owner).Distinct())
                {
                    var frame = SnapshotLocked(owner, DateTimeOffset.UtcNow);
                    var changed = frame.P.Where(p => !p.D && (!p.A || !completed.Contains(p.I))).ToArray();
                    if (changed.Length > 0) frames.Add((owner, new(frame.T, changed)));
                }
            }
            foreach (var item in frames)
            {
                await hub.Clients.Group(Group(item.Owner)).SendAsync("ArmyFrame", item.Frame, stoppingToken);
                foreach (var position in item.Frame.P.Where(p => p.A || p.D)) completed.Add(position.I);
            }
            }
            finally { publishGate.Release(); }
        }
    }
}
