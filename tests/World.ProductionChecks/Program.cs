using System.Reflection;
using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Economy;
using StrikeSector.World.Infrastructure.Persistence;
using StrikeSector.World.Infrastructure.Map;

// Uses only connection-local temporary tables; no live data is read or changed.
await using var db = new WorldDbContextFactory().CreateDbContext([]);
await db.Database.OpenConnectionAsync();
await using var transaction = await db.Database.BeginTransactionAsync();
await db.Database.ExecuteSqlRawAsync("""
    CREATE TEMP TABLE "ResourceDefinitions" ("Id" uuid PRIMARY KEY, "ProductionAmountPerTick" int,
        "ProductionIntervalSeconds" int, "InitialAmount" int);
    CREATE TEMP TABLE "Settlements" ("Id" uuid PRIMARY KEY, "OwnerPlayFabId" text, "ProductionStartedAt" timestamptz);
    CREATE TEMP TABLE "SettlementProduction" ("SettlementId" uuid, "ResourceDefinitionId" uuid,
        "AmountPerTick" int, "IntervalSeconds" int, "CreditedThrough" timestamptz,
        PRIMARY KEY ("SettlementId", "ResourceDefinitionId"));
    CREATE TEMP TABLE "PlayerResources" ("PlayFabId" text, "ResourceDefinitionId" uuid, "Amount" bigint,
        PRIMARY KEY ("PlayFabId", "ResourceDefinitionId"));
    """);
var resource = Guid.NewGuid();
var city = Guid.NewGuid();
var start = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
await db.Database.ExecuteSqlInterpolatedAsync($"""
    INSERT INTO "ResourceDefinitions" VALUES ({resource}, 3, 10, 100);
    INSERT INTO "Settlements" VALUES ({city}, 'player', {start});
    """);
var method = typeof(WorldResourceProductionProcessor).GetMethod("CreditDueAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
async Task Tick(int seconds) => await (Task<List<string>>)method.Invoke(null, [db, start.AddSeconds(seconds), CancellationToken.None])!;
async Task AssertAmount(long expected)
{
    var actual = await db.Database.SqlQueryRaw<long>("""SELECT "Amount" AS "Value" FROM "PlayerResources" WHERE "PlayFabId" = 'player'""").SingleAsync();
    if (actual != expected) throw new Exception($"Expected {expected}, got {actual}.");
}
await Tick(0); // Missing rows start their clock now.
await Tick(10);
await AssertAmount(103); // Initial deposit is granted once alongside first tick.
await Tick(10);
await AssertAmount(103); // Retrying cannot double-credit.
await db.Database.ExecuteSqlRawAsync("""UPDATE "SettlementProduction" SET "AmountPerTick" = 7, "IntervalSeconds" = 999""");
await Tick(30);
await AssertAmount(117); // City upgrade, two global ticks, ignoring stale local interval.
await db.Database.ExecuteSqlRawAsync("""UPDATE "ResourceDefinitions" SET "ProductionAmountPerTick" = 500""");
await Tick(40);
await AssertAmount(124); // New default never overwrites an existing city.
await db.Database.ExecuteSqlRawAsync("""UPDATE "ResourceDefinitions" SET "ProductionIntervalSeconds" = 0""");
await Tick(100);
await AssertAmount(124); // Disabled production neither divides by zero nor pays out.
// The admin update settles the old interval then resets clocks before enabling a new interval.
await db.Database.ExecuteSqlInterpolatedAsync($"""
    UPDATE "SettlementProduction" SET "CreditedThrough" = {start.AddSeconds(100)};
    UPDATE "ResourceDefinitions" SET "ProductionIntervalSeconds" = 5;
    """);
await Tick(105);
await AssertAmount(131);
await db.Database.ExecuteSqlRawAsync("""UPDATE "SettlementProduction" SET "AmountPerTick" = 0""");
await Tick(115);
await AssertAmount(131);
await db.Database.ExecuteSqlRawAsync("""UPDATE "SettlementProduction" SET "AmountPerTick" = 9""");
await Tick(120);
await AssertAmount(140); // Zero-production ticks advance the clock, with no later windfall.
// Reusing the same city for a fresh player resets its old production to today's default.
await db.Database.ExecuteSqlRawAsync("""
    DELETE FROM "PlayerResources";
    UPDATE "ResourceDefinitions" SET "ProductionAmountPerTick" = 1;
    UPDATE "SettlementProduction" SET "AmountPerTick" = 5;
    """);
var initialize = typeof(WorldPlayerService).GetMethod("InitializeNewPlayerProductionAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
await (Task<int>)initialize.Invoke(null, [db, city, start.AddSeconds(120), CancellationToken.None])!;
await Tick(125);
await AssertAmount(101); // Fresh initial deposit plus 1, not the previous city's 5.
await Tick(130);
await AssertAmount(102);
await transaction.RollbackAsync();
Console.WriteLine("Production checks passed (temporary tables; transaction rolled back).");
