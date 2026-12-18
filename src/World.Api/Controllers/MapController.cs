using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Domain.Contracts;
using StrikeSector.World.Domain.Map;
using StrikeSector.World.Domain.Economy;
using StrikeSector.World.Domain.Team;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Map;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Api.Hubs;

namespace StrikeSector.World.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/map")]
public sealed class MapController : ControllerBase
{
    private readonly WorldDbContext _db;
    private readonly WorldBoundsService _bounds;
    private readonly WorldPlayerService _players;
    private readonly WorldTerrainPaintService _paint;
    private readonly WorldCache _cache;
    private readonly IHubContext<MapHub> _hub;

    public MapController(WorldDbContext db, WorldBoundsService bounds, WorldPlayerService players,
        WorldTerrainPaintService paint, WorldCache cache, IHubContext<MapHub> hub)
    {
        _db = db;
        _bounds = bounds;
        _players = players;
        _paint = paint;
        _cache = cache;
        _hub = hub;
    }

    [HttpGet("player-position")]
    public async Task<ActionResult<WorldPlayerPositionDto>> GetPlayerPosition(CancellationToken cancellationToken)
    {
        var playFabId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playFabId))
            return Unauthorized();

        var displayName = User.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? User.FindFirstValue(ClaimTypes.Name);

        try
        {
            var (player, isNew) = await _players.GetOrAssignAsync(playFabId, displayName, cancellationToken);
            var resources = await _players.ListWalletAsync(player.PlayFabId, cancellationToken);
            return Ok(new WorldPlayerPositionDto(player.PlayFabId, player.X, player.Y, isNew, resources));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("starting-cities")]
    public async Task<ActionResult<IReadOnlyList<WorldStartingCityDto>>> GetStartingCities(
        CancellationToken cancellationToken, [FromQuery] int offset = 0, [FromQuery] int limit = 100)
    {
        return Ok(await _players.ListAvailableStartingCitiesAsync(cancellationToken, offset, limit));
    }

    [HttpPost("starting-city")]
    public async Task<ActionResult<WorldPlayerPositionDto>> ChooseStartingCity(
        [FromBody] ChooseStartingCityRequest request,
        CancellationToken cancellationToken)
    {
        var playFabId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playFabId))
            return Unauthorized();
        if (request is null || request.CityId == Guid.Empty)
            return BadRequest("Choose a starting city.");

        var displayName = User.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? User.FindFirstValue(ClaimTypes.Name);
        try
        {
            var (player, isNew) = await _players.GetOrAssignAsync(
                playFabId, displayName, cancellationToken, request.CityId);
            var resources = await _players.ListWalletAsync(player.PlayFabId, cancellationToken);
            return Ok(new WorldPlayerPositionDto(player.PlayFabId, player.X, player.Y, isNew, resources));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    public sealed record ChooseStartingCityRequest(Guid CityId);

    public sealed record CityAssaultRequest(long ArmyId, string UnitId, int Amount);

    [HttpPost("cities/{cityId:guid}/assault")]
    public async Task<IActionResult> AssaultCity(Guid cityId, [FromBody] CityAssaultRequest request,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies,
        CancellationToken cancellationToken)
    {
        string? playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId)) return Unauthorized();
        if (request is null || string.IsNullOrWhiteSpace(request.UnitId) || request.Amount <= 0)
            return BadRequest("Choose a positive unit stack.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var city = await _db.Settlements.SingleOrDefaultAsync(s => s.Id == cityId, cancellationToken);
        if (city is null) return NotFound("City no longer exists.");
        if (city.OwnerPlayFabId == playerId) return Conflict("City is already yours.");
        if (city.OwnerPlayFabId is not null) return Conflict("Only bot cities can be assaulted here.");
        string token;
        try { token = armies.GetArrivedAssaultToken(playerId, request.ArmyId, city.X, city.Y); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        var reservation = await _db.ArmyUnitReservations.SingleOrDefaultAsync(u => u.Token == token &&
            u.PlayFabId == playerId && u.UnitId == request.UnitId, cancellationToken);
        if (reservation is null || reservation.Amount < request.Amount)
            return Conflict("The attacking army does not have that many units remaining.");

        int initialDefenders = await _db.GameSettings.AsNoTracking().Where(s => s.Id == 1)
            .Select(s => (int?)s.BotHeadquarterInitialUnitCount).SingleOrDefaultAsync(cancellationToken) ?? 10;
        int defenders = city.DefenderCount ?? initialDefenders;
        reservation.Amount -= request.Amount;
        bool captured = request.Amount > defenders;
        int remaining = Math.Abs(defenders - request.Amount);
        city.DefenderCount = remaining;
        if (captured)
        {
            var now = DateTimeOffset.UtcNow;
            city.OwnerPlayFabId = playerId;
            city.ProductionStartedAt = now;
            // Keep this city's configured production rates; start crediting its new owner now.
            await _db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "SettlementProduction" SET "CreditedThrough" = {now}
                WHERE "SettlementId" = {city.Id}
                """, cancellationToken);
            await _db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "SettlementProduction"
                    ("SettlementId", "ResourceDefinitionId", "AmountPerTick", "IntervalSeconds", "CreditedThrough")
                SELECT {city.Id}, r."Id", r."ProductionAmountPerTick",
                       GREATEST(1, r."ProductionIntervalSeconds"), {now}
                FROM "ResourceDefinitions" r
                ON CONFLICT ("SettlementId", "ResourceDefinitionId") DO NOTHING
                """, cancellationToken);
        }
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Wallet(playerId), cancellationToken);
        var wallet = await _players.ListWalletAsync(playerId, cancellationToken);
        try
        {
            await _hub.Clients.User(playerId).SendAsync("WorldResources",
                new WorldResourcesDto { Resources = wallet }, cancellationToken);
        }
        catch (Exception) { }
        return Ok(new { cityId, captured, ownerPlayFabId = city.OwnerPlayFabId,
            defenderCount = remaining, resources = wallet });
    }

    [HttpGet("cities/{cityId:guid}/resources")]
    public async Task<IActionResult> GetCityResources(Guid cityId, CancellationToken cancellationToken)
    {
        var city = await _db.Settlements.AsNoTracking()
            .Where(s => s.Id == cityId)
            .Select(s => new { s.Id, s.OwnerPlayFabId })
            .SingleOrDefaultAsync(cancellationToken);
        if (city is null) return NotFound("City no longer exists.");

        var resources = await _db.ResourceDefinitions.AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .Select(resource => new
            {
                resource.Name,
                Amount = city.OwnerPlayFabId == null ? 0L : _db.PlayerResources
                    .Where(wallet => wallet.PlayFabId == city.OwnerPlayFabId && wallet.ResourceDefinitionId == resource.Id)
                    .Select(wallet => (long?)wallet.Amount).FirstOrDefault() ?? 0L,
                ProductionPerTick = _db.SettlementProduction
                    .Where(rate => rate.SettlementId == city.Id && rate.ResourceDefinitionId == resource.Id)
                    .Select(rate => (int?)rate.AmountPerTick).FirstOrDefault()
                    ?? resource.ProductionAmountPerTick
            })
            .ToListAsync(cancellationToken);
        return Ok(new { CityId = city.Id, Resources = resources });
    }

    [HttpGet("bounds")]
    public async Task<ActionResult<WorldBoundsDto>> GetBounds(CancellationToken cancellationToken)
    {
        var bounds = await _bounds.GetAsync(cancellationToken);
        return Ok(new WorldBoundsDto(bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY));
    }

    [HttpGet("cities/{cityId:guid}/attack-duration")]
    public async Task<IActionResult> GetAttackDuration(Guid cityId,
        [FromServices] IConfiguration configuration, CancellationToken cancellationToken)
    {
        var playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId))
            return Unauthorized();
        var player = await _db.Players.AsNoTracking()
            .SingleOrDefaultAsync(p => p.PlayFabId == playerId, cancellationToken);
        if (player is null)
            return Conflict("Load your city before requesting travel time.");
        var city = await _db.Settlements.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == cityId, cancellationToken);
        if (city is null)
            return NotFound("City no longer exists.");
        if (city.OwnerPlayFabId == playerId || (city.X == player.X && city.Y == player.Y))
            return BadRequest("You cannot attack your own city.");

        int secondsPerHex = await _db.TravelSettings.AsNoTracking()
            .Where(s => s.Id == 1).Select(s => (int?)s.SecondsPerHex)
            .SingleOrDefaultAsync(cancellationToken)
            ?? configuration.GetValue<int>("Travel:SecondsPerHex", 60);
        if (secondsPerHex <= 0)
            return Problem("Travel:SecondsPerHex must be positive.");
        int distance = StrikeSector.World.Domain.Map.WorldTerrain.HexDistance(player.X, player.Y, city.X, city.Y);
        return Ok(new { cityId = city.Id, distanceHexes = distance,
            durationSeconds = (long)distance * secondsPerHex });
    }

    [HttpGet("unit-catalog")]
    public async Task<IActionResult> GetUnitCatalog([FromQuery] string clanName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clanName))
            return BadRequest("A player clan is required.");
        var clan = await _db.UnitClans.AsNoTracking().Include(c => c.Units).ThenInclude(u => u.Costs)
            .SingleOrDefaultAsync(c => c.Name.ToLower() == clanName.Trim().ToLower(), cancellationToken);
        if (clan is null)
            return NotFound("Player clan is not configured on the server.");
        var playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Dictionary<string, long> owned = string.IsNullOrEmpty(playerId) ? new() : await _db.PlayerUnits.AsNoTracking()
            .Where(u => u.PlayFabId == playerId).ToDictionaryAsync(u => u.UnitId, u => u.Amount, cancellationToken);
        var wallet = string.IsNullOrEmpty(playerId)
            ? new List<StrikeSector.World.Domain.Contracts.WorldPlayerResourceDto>()
            : await _players.ListWalletAsync(playerId, cancellationToken);
        var resourceNames = await _db.ResourceDefinitions.AsNoTracking()
            .ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
        var activeOrders = await _db.UnitBuildOrders.AsNoTracking()
            .Where(o => o.PlayFabId == playerId && o.DueAt.HasValue)
            .Select(o => new { o.UnitId, o.OrderId, o.SecondsPerUnit, o.DueAt, o.Remaining })
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var progress = activeOrders.ToLookup(o => o.UnitId,
            o => Progress(o.OrderId, o.Remaining, o.SecondsPerUnit, o.DueAt!.Value, now));
        return Ok(new UnitCatalogDto
        {
            ClanId = clan.Id, ClanName = clan.Name,
            Resources = wallet.Select(r => new UnitResourceDto { Name = r.Name, Amount = r.Amount }).ToList(),
            Units = clan.Units.OrderBy(u => u.Id).Select(u => new UnitCatalogEntryDto
            {
                Id = u.Id, DisplayName = u.DisplayName, GenerationSeconds = u.GenerationSeconds, SecondsPerHex = u.InitialSecondsPerHex,
                IsAir = u.IsAir, IsGround = u.IsGround, IsWater = u.IsWater,
                ReadyAmount = owned.GetValueOrDefault(u.Id), ActiveOrders = progress[u.Id].ToList(),
                Costs = resourceNames.Select(resource => new UnitCostDto
                {
                    ResourceName = resource.Value,
                    Amount = u.Costs.FirstOrDefault(c => c.ResourceDefinitionId == resource.Key)?.Amount ?? 0
                }).ToList()
            }).ToList()
        });
    }

    [HttpPost("units/build")]
    public async Task<IActionResult> BuildUnits([FromQuery] string clanName, [FromBody] BuildUnitsRequest request,
        CancellationToken cancellationToken)
    {
        string? playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(clanName) || string.IsNullOrWhiteSpace(request?.UnitId) ||
            !Guid.TryParseExact(request.OrderId, "N", out _) || request.Amount < 1 || request.Amount > 1000)
            return BadRequest("Choose a unit and a build amount from 1 to 1000.");
        var clan = await _db.UnitClans.AsNoTracking().SingleOrDefaultAsync(c => c.Name.ToLower() == clanName.Trim().ToLower(), cancellationToken);
        if (clan is null) return NotFound("Player clan is not configured on the server.");
        var unit = await _db.ClanUnits.AsNoTracking().Include(u => u.Costs)
            .SingleOrDefaultAsync(u => u.Id == request.UnitId && u.ClanId == clan.Id, cancellationToken);
        if (unit is null) return BadRequest("This unit is not configured for the selected clan.");
        if (!await _db.Players.AnyAsync(p => p.PlayFabId == playerId, cancellationToken))
            return Conflict("Load your world position before ordering units.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
        var previousOrder = await _db.UnitBuildOrders.AsNoTracking()
            .SingleOrDefaultAsync(o => o.OrderId == request.OrderId, cancellationToken);
        if (previousOrder is not null)
        {
            if (previousOrder.PlayFabId != playerId || previousOrder.UnitId != unit.Id || previousOrder.AmountBuilt != request.Amount)
                return Conflict("This order ID has already been used for a different build order.");
            await transaction.CommitAsync(cancellationToken);
            await _cache.RemoveAsync(WorldCacheKeys.Wallet(playerId), cancellationToken);
            var replayWallet = await _players.ListWalletAsync(playerId, cancellationToken);
            long currentReadyAmount = await _db.PlayerUnits.AsNoTracking()
                .Where(u => u.PlayFabId == playerId && u.UnitId == unit.Id)
                .Select(u => (long?)u.Amount).SingleOrDefaultAsync(cancellationToken) ?? 0;
            try
            {
                await _hub.Clients.User(playerId).SendAsync("WorldResources",
                    new WorldResourcesDto { Resources = replayWallet }, cancellationToken);
            }
            catch (Exception) { }
            return Ok(new BuildUnitsResponse(unit.Id, previousOrder.AmountBuilt, currentReadyAmount, replayWallet, previousOrder.DueAt.HasValue,
                previousOrder.DueAt is { } due ? Progress(previousOrder.OrderId, previousOrder.Remaining, previousOrder.SecondsPerUnit, due, DateTimeOffset.UtcNow) : null));
        }
        if (unit.Costs.Any(c => c.Amount > long.MaxValue / request.Amount))
            return Conflict("This unit has an invalid server cost configuration.");
        var costs = unit.Costs.Where(c => c.Amount > 0).ToDictionary(c => c.ResourceDefinitionId,
            c => c.Amount * request.Amount);
        var wallets = await _db.PlayerResources.Where(r => r.PlayFabId == playerId && costs.Keys.Contains(r.ResourceDefinitionId))
            .ToListAsync(cancellationToken);
        foreach (var cost in costs)
        {
            var wallet = wallets.SingleOrDefault(r => r.ResourceDefinitionId == cost.Key);
            if (wallet is null || wallet.Amount < cost.Value)
            {
                var name = await _db.ResourceDefinitions.Where(r => r.Id == cost.Key).Select(r => r.Name).SingleOrDefaultAsync(cancellationToken);
                return Conflict($"Not enough {name ?? "resources"} to build {request.Amount} {unit.Id}.");
            }
        }
        foreach (var cost in costs)
            wallets.Single(r => r.ResourceDefinitionId == cost.Key).Amount -= cost.Value;

        var reserve = await _db.PlayerUnits.SingleOrDefaultAsync(u => u.PlayFabId == playerId && u.UnitId == unit.Id, cancellationToken);
        if (reserve is null)
        {
            reserve = new WorldPlayerUnit { PlayFabId = playerId, UnitId = unit.Id };
            _db.PlayerUnits.Add(reserve);
        }
        if (reserve.Amount > long.MaxValue - request.Amount)
            return Conflict("The unit reserve is full.");
        var createdAt = DateTimeOffset.UtcNow;
        DateTimeOffset? dueAt = null;
        var tail = await _db.UnitBuildOrders.AsNoTracking()
            .Where(o => o.PlayFabId == playerId && o.UnitId == unit.Id && o.DueAt.HasValue)
            .OrderByDescending(o => o.DueAt).FirstOrDefaultAsync(cancellationToken);
        var start = createdAt;
        if (tail?.DueAt is { } nextDue)
        {
            var tailEnd = nextDue.AddSeconds((long)(tail.Remaining - 1) * tail.SecondsPerUnit);
            if (tailEnd > start) start = tailEnd;
        }
        if (unit.GenerationSeconds == 0 && start == createdAt)
            reserve.Amount += request.Amount;
        else
        {
            long seconds = (long)unit.GenerationSeconds * request.Amount;
            if (seconds >= (DateTimeOffset.MaxValue - start).TotalSeconds)
                return BadRequest("Build duration exceeds the supported range.");
            dueAt = start.AddSeconds(unit.GenerationSeconds);
        }
        _db.UnitBuildOrders.Add(new WorldUnitBuildOrder
        {
            OrderId = request.OrderId, PlayFabId = playerId, UnitId = unit.Id,
            AmountBuilt = request.Amount, ReadyAmount = reserve.Amount, CreatedAt = createdAt, DueAt = dueAt,
            Remaining = dueAt.HasValue ? request.Amount : 0, SecondsPerUnit = unit.GenerationSeconds
        });
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _cache.RemoveAsync(WorldCacheKeys.Wallet(playerId), cancellationToken);
        var updatedWallet = await _players.ListWalletAsync(playerId, cancellationToken);
        try
        {
            await _hub.Clients.User(playerId).SendAsync("WorldResources",
                new WorldResourcesDto { Resources = updatedWallet }, cancellationToken);
        }
        catch (Exception) { /* The committed order and HTTP response remain authoritative. */ }
        return Ok(new BuildUnitsResponse(unit.Id, request.Amount, reserve.Amount, updatedWallet, dueAt.HasValue,
            dueAt.HasValue ? Progress(request.OrderId, request.Amount, unit.GenerationSeconds, dueAt.Value, DateTimeOffset.UtcNow) : null));
    }

    private sealed class UnitCatalogDto
    {
        public Guid ClanId { get; init; }
        public string ClanName { get; init; } = string.Empty;
        public List<UnitResourceDto> Resources { get; init; } = [];
        public List<UnitCatalogEntryDto> Units { get; init; } = [];
    }

    private sealed class UnitResourceDto { public string Name { get; init; } = string.Empty; public long Amount { get; init; } }
    private sealed class UnitCostDto { public string ResourceName { get; init; } = string.Empty; public long Amount { get; init; } }
    private sealed record BuildUnitsResponse(string UnitId, int AmountBuilt, long ReadyAmount, IReadOnlyList<StrikeSector.World.Domain.Contracts.WorldPlayerResourceDto> Resources, bool Pending, BuildProgress? Progress);
    private sealed record BuildProgress(string OrderId, int Quantity, double DurationSeconds, double RemainingSeconds);
    private static BuildProgress Progress(string id, int quantity, int seconds, DateTimeOffset due, DateTimeOffset now) =>
        new(id, quantity, seconds, Math.Max(0, (due - now).TotalSeconds));

    private sealed class UnitCatalogEntryDto
    {
        public List<BuildProgress> ActiveOrders { get; init; } = [];
        public string Id { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public int GenerationSeconds { get; init; }
        public decimal SecondsPerHex { get; init; }
        public bool IsAir { get; init; }
        public bool IsGround { get; init; }
        public bool IsWater { get; init; }
        public long ReadyAmount { get; init; }
        public List<UnitCostDto> Costs { get; init; } = [];
    }

    [HttpPost("cities/{cityId:guid}/attack-preview")]
    public async Task<IActionResult> PreviewAttack(Guid cityId, [FromQuery] string clanName,
        [FromBody] AttackPreviewRequest request,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies, CancellationToken cancellationToken)
    {
        var playerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playerId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(clanName) || request?.Units is null || request.Units.Count == 0)
            return BadRequest("Select at least one unit.");
        var player = await _db.Players.AsNoTracking().SingleOrDefaultAsync(p => p.PlayFabId == playerId, cancellationToken);
        var city = await _db.Settlements.AsNoTracking().SingleOrDefaultAsync(s => s.Id == cityId, cancellationToken);
        if (player is null || city is null) return NotFound("Player or target city no longer exists.");
        if (city.OwnerPlayFabId == playerId || (city.X == player.X && city.Y == player.Y)) return BadRequest("You cannot attack your own city.");
        var clan = await _db.UnitClans.AsNoTracking().SingleOrDefaultAsync(c => c.Name.ToLower() == clanName.Trim().ToLower(), cancellationToken);
        if (clan is null) return NotFound("Player clan is not configured on the server.");
        var ids = request.Units.Where(u => u.Amount > 0).Select(u => u.UnitId).Distinct().ToList();
        if (ids.Count == 0 || request.Units.Count > 128 || request.Units.Any(u => u.Amount <= 0))
            return BadRequest("Select positive unit quantities.");
        var units = await _db.ClanUnits.AsNoTracking().Where(u => u.ClanId == clan.Id && ids.Contains(u.Id)).ToListAsync(cancellationToken);
        if (units.Count != ids.Count) return BadRequest("The deck contains an invalid unit for this clan.");
        if (ids.Count != request.Units.Count) return BadRequest("Select each unit type only once.");
        var ownedCounts = await _db.PlayerUnits.AsNoTracking().Where(u => u.PlayFabId == playerId && ids.Contains(u.UnitId))
            .ToDictionaryAsync(u => u.UnitId, u => u.Amount, cancellationToken);
        foreach (var selection in request.Units)
            if (ownedCounts.GetValueOrDefault(selection.UnitId) < selection.Amount)
                return Conflict($"Not enough {selection.UnitId} units ready. Build units before attacking.");
        var bounds = await _bounds.GetAsync(cancellationToken);
        var paint = await _paint.GetMapAsync(cancellationToken);
        bool allAir = units.All(u => u.IsAir && !u.IsGround && !u.IsWater);
        var path = FindRoute(player.X, player.Y, city.X, city.Y, bounds, paint,
                units.All(u => u.IsAir || u.IsGround), units.All(u => u.IsAir || u.IsWater), allAir);
        if (path is null)
            return Conflict("No valid route exists for the selected units.");
        int distance = path.Length / 2 - 1;
        var slowest = units.OrderByDescending(u => u.InitialSecondsPerHex).First();
        if (slowest.InitialSecondsPerHex <= 0) return Conflict("Unit speed must be positive.");
        string token;
        try { token = armies.Preview(playerId, path, (double)slowest.InitialSecondsPerHex,
            System.Text.Json.JsonSerializer.Serialize(new { clan.Id, request.Units, cityId })); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        return Ok(new { cityId, token, path, distanceHexes = distance, slowestUnitId = slowest.Id,
            routeLengthHexes = distance,
            durationSeconds = (long)Math.Ceiling(distance * slowest.InitialSecondsPerHex) });
    }

    private static int[]? FindRoute(int startX, int startY, int targetX, int targetY,
        WorldBounds bounds, IReadOnlyDictionary<(int X, int Y), TerrainPaintKind> paint,
        bool canAllLand, bool canAllWater, bool allAir)
    {
        if (!allAir && (!CanEnter(startX, startY, bounds, paint, canAllLand, canAllWater) ||
            !CanEnter(targetX, targetY, bounds, paint, canAllLand, canAllWater)))
            return null;

        var start = (X: startX, Y: startY);
        var target = (X: targetX, Y: targetY);
        var distances = new Dictionary<(int X, int Y), int> { [start] = 0 };
        var queue = new Queue<(int X, int Y)>();
        var parents = new Dictionary<(int X, int Y), (int X, int Y)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == target)
            {
                var cells = new List<(int X, int Y)> { current };
                while (current != start) { current = parents[current]; cells.Add(current); }
                cells.Reverse();
                return cells.SelectMany(c => new[] { c.X, c.Y }).ToArray();
            }
            foreach (var next in Neighbors(current.X, current.Y))
            {
                if (next.X < bounds.MinX || next.X > bounds.MaxX || next.Y < bounds.MinY || next.Y > bounds.MaxY ||
                    distances.ContainsKey(next) || (!allAir && !CanEnter(next.X, next.Y, bounds, paint, canAllLand, canAllWater)))
                    continue;
                distances[next] = distances[current] + 1;
                parents[next] = current;
                queue.Enqueue(next);
            }
        }
        return null;
    }

    public sealed class LaunchRequest { public string Token { get; init; } = ""; }
    [HttpPost("armies")]
    public async Task<IActionResult> LaunchArmy([FromBody] LaunchRequest request,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies, CancellationToken cancellationToken)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(owner)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Token)) return BadRequest("Preview token is required.");
        try
        {
            string deck = armies.GetDeck(owner, request.Token);
            var selections = ParseDeckUnits(deck);
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
            bool alreadyReserved = await _db.ArmyUnitReservations.AnyAsync(r => r.Token == request.Token && r.PlayFabId == owner, cancellationToken);
            if (!alreadyReserved)
            {
                foreach (var selection in selections)
                {
                    var stock = await _db.PlayerUnits.SingleOrDefaultAsync(u => u.PlayFabId == owner && u.UnitId == selection.UnitId, cancellationToken);
                    if (stock is null || stock.Amount < selection.Amount)
                        return Conflict($"Not enough {selection.UnitId} units remain in reserve. Preview your attack again.");
                    stock.Amount -= selection.Amount;
                    _db.ArmyUnitReservations.Add(new WorldArmyUnitReservation
                    {
                        Token = request.Token, PlayFabId = owner, UnitId = selection.UnitId, Amount = selection.Amount
                    });
                }
                await _db.SaveChangesAsync(cancellationToken);
            }
            long armyId = await armies.LaunchAndPublishAsync(owner, request.Token);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { id = armyId });
        }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
    }

    private static List<AttackPreviewUnit> ParseDeckUnits(string deck)
    {
        using var document = JsonDocument.Parse(deck);
        var unitsProperty = document.RootElement.EnumerateObject()
            .FirstOrDefault(p => string.Equals(p.Name, "Units", StringComparison.OrdinalIgnoreCase));
        if (unitsProperty.Value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Attack preview does not contain a valid unit deck.");
        var result = new List<AttackPreviewUnit>();
        foreach (var item in unitsProperty.Value.EnumerateArray())
        {
            string? id = item.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, "UnitId", StringComparison.OrdinalIgnoreCase)).Value.GetString();
            int amount = item.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, "Amount", StringComparison.OrdinalIgnoreCase)).Value.GetInt32();
            if (string.IsNullOrWhiteSpace(id) || amount <= 0)
                throw new InvalidOperationException("Attack preview contains an invalid unit selection.");
            result.Add(new AttackPreviewUnit { UnitId = id, Amount = amount });
        }
        if (result.Count == 0 || result.GroupBy(u => u.UnitId, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Attack preview contains an invalid unit selection.");
        return result;
    }

    public sealed class BuildUnitsRequest
    {
        public string OrderId { get; init; } = string.Empty;
        public string UnitId { get; init; } = string.Empty;
        public int Amount { get; init; } = 1;
    }

    [HttpPost("armies/{id:long}/return")]
    public async Task<IActionResult> ReturnArmy(long id,
        [FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies,
        CancellationToken cancellationToken)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(owner)) return Unauthorized();
        try
        {
            var target = armies.GetArrivedTarget(owner, id);
            await armies.ReturnAndPublishAsync(owner, id);
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            await WorldResourceProductionProcessor.LockWorldAsync(_db, cancellationToken);
            var city = await _db.Settlements.SingleOrDefaultAsync(s => s.X == target.X && s.Y == target.Y,
                cancellationToken);
            int? resetCount = null;
            if (city is { OwnerPlayFabId: null })
            {
                city.DefenderCount = null;
                await _db.SaveChangesAsync(cancellationToken);
                resetCount = await _db.GameSettings.AsNoTracking().Where(s => s.Id == 1)
                    .Select(s => (int?)s.BotHeadquarterInitialUnitCount)
                    .SingleOrDefaultAsync(cancellationToken) ?? 10;
            }
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { cityId = city?.Id, defenderCount = resetCount });
        }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
    }

    [HttpGet("armies/history")]
    public IActionResult ArmyHistory([FromServices] StrikeSector.World.Api.Hosted.ArmyMovementService armies)
    {
        string? owner = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrEmpty(owner) ? Unauthorized() : Ok(armies.History(owner));
    }

    private static bool CanEnter(int x, int y, WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind> paint, bool canAllLand, bool canAllWater)
    {
        var kind = WorldTerrain.ResolveKind(x, y, bounds, paint);
        return kind == TerrainPaintKind.Land ? canAllLand : kind == TerrainPaintKind.Water && canAllWater;
    }

    private static IEnumerable<(int X, int Y)> Neighbors(int x, int y)
    {
        var offsets = (x & 1) == 0
            ? new[] { (Dx: 1, Dy: 0), (Dx: 1, Dy: -1), (Dx: 0, Dy: -1), (Dx: -1, Dy: -1), (Dx: -1, Dy: 0), (Dx: 0, Dy: 1) }
            : new[] { (Dx: 1, Dy: 1), (Dx: 1, Dy: 0), (Dx: 0, Dy: -1), (Dx: -1, Dy: 0), (Dx: -1, Dy: 1), (Dx: 0, Dy: 1) };
        for (int i = 0; i < offsets.Length; i++)
            yield return (x + offsets[i].Dx, y + offsets[i].Dy);
    }

    public sealed class AttackPreviewRequest
    {
        public List<AttackPreviewUnit> Units { get; init; } = [];
    }

    public sealed class AttackPreviewUnit
    {
        public string UnitId { get; init; } = string.Empty;
        public int Amount { get; init; }
    }

    [HttpGet("viewport")]
    public async Task<ActionResult<MapViewportDto>> GetViewport(
        [FromQuery] int minX,
        [FromQuery] int minY,
        [FromQuery] int maxX,
        [FromQuery] int maxY,
        CancellationToken cancellationToken)
    {
        if (maxX < minX || maxY < minY)
            return BadRequest("Viewport max must be greater than or equal to min.");

        if (maxX - minX > 64 || maxY - minY > 64)
            return BadRequest("Viewport is too large.");

        var bounds = await _bounds.GetAsync(cancellationToken);
        minX = Math.Clamp(minX, bounds.MinX, bounds.MaxX);
        minY = Math.Clamp(minY, bounds.MinY, bounds.MaxY);
        maxX = Math.Clamp(maxX, bounds.MinX, bounds.MaxX);
        maxY = Math.Clamp(maxY, bounds.MinY, bounds.MaxY);
        if (maxX < minX || maxY < minY)
            return BadRequest("Viewport is outside world bounds.");

        var tiles = await _db.Tiles
            .AsNoTracking()
            .Where(t => t.X >= minX && t.X <= maxX && t.Y >= minY && t.Y <= maxY)
            .Select(t => new TileDto(
                t.Id,
                t.X,
                t.Y,
                t.OwnerTeam,
                t.Station == null
                    ? null
                    : new StationDto(t.Station.Id, t.Station.Type, t.Station.OwnerTeam, t.Station.PlayerId)))
            .ToListAsync(cancellationToken);

        return Ok(new MapViewportDto(tiles));
    }
}
