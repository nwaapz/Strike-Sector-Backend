using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Cache;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Economy;

public sealed class WorldResourceProductionProcessor(WorldDbContext db, WorldCache cache)
{
    // Shared with settlement assignment and administrative changes to the live world.
    public static Task LockWorldAsync(WorldDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(193701, 1)", cancellationToken);

    public async Task<IReadOnlyList<string>> ProcessAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockWorldAsync(db, cancellationToken);
        var affected = await CreditDueAsync(db, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await cache.RemoveManyAsync(affected.Select(WorldCacheKeys.Wallet), cancellationToken);
        return affected;
    }

    internal static async Task<List<string>> CreditDueAsync(WorldDbContext db, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Repair missing resource rows without resetting a city's customized production.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SettlementProduction"
                ("SettlementId", "ResourceDefinitionId", "AmountPerTick", "IntervalSeconds", "CreditedThrough")
            SELECT s."Id", r."Id", r."ProductionAmountPerTick",
                   GREATEST(1, r."ProductionIntervalSeconds"), {now}
            FROM "Settlements" s CROSS JOIN "ResourceDefinitions" r
            WHERE s."OwnerPlayFabId" IS NOT NULL
            ON CONFLICT ("SettlementId", "ResourceDefinitionId") DO NOTHING
            """, cancellationToken);

        return await db.Database.SqlQuery<string>($"""
            WITH due AS (
                SELECT p."SettlementId", p."ResourceDefinitionId", s."OwnerPlayFabId",
                       p."AmountPerTick", r."ProductionIntervalSeconds" AS "IntervalSeconds",
                       COALESCE(p."CreditedThrough", s."ProductionStartedAt") AS since,
                       floor(extract(epoch FROM (
                           {now} - COALESCE(p."CreditedThrough", s."ProductionStartedAt")
                       )) / NULLIF(r."ProductionIntervalSeconds", 0))::bigint AS ticks
                FROM "SettlementProduction" p JOIN "Settlements" s ON s."Id" = p."SettlementId"
                JOIN "ResourceDefinitions" r ON r."Id" = p."ResourceDefinitionId"
                WHERE s."OwnerPlayFabId" IS NOT NULL AND r."ProductionIntervalSeconds" > 0
            ), progress AS (
                UPDATE "SettlementProduction" p
                SET "CreditedThrough" = d.since + (d.ticks * d."IntervalSeconds") * interval '1 second'
                FROM due d
                WHERE p."SettlementId" = d."SettlementId"
                  AND p."ResourceDefinitionId" = d."ResourceDefinitionId" AND d.ticks > 0
                RETURNING d."OwnerPlayFabId", d."ResourceDefinitionId", d.ticks * d."AmountPerTick" AS amount
            ), wallets AS (
                INSERT INTO "PlayerResources" ("PlayFabId", "ResourceDefinitionId", "Amount")
                SELECT p."OwnerPlayFabId", p."ResourceDefinitionId", p.amount + r."InitialAmount"
                FROM progress p JOIN "ResourceDefinitions" r ON r."Id" = p."ResourceDefinitionId"
                ON CONFLICT ("PlayFabId", "ResourceDefinitionId") DO UPDATE
                SET "Amount" = "PlayerResources"."Amount" + EXCLUDED."Amount" -
                    (SELECT r."InitialAmount" FROM "ResourceDefinitions" r WHERE r."Id" = EXCLUDED."ResourceDefinitionId")
                RETURNING "PlayFabId"
            )
            SELECT DISTINCT "PlayFabId" AS "Value" FROM wallets
            """).ToListAsync(cancellationToken);
    }
}
