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

    internal static Task<List<string>> CreditDueAsync(WorldDbContext db, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        db.Database.SqlQuery<string>($"""
            WITH due AS (
                SELECT p."SettlementId", p."ResourceDefinitionId", s."OwnerPlayFabId",
                       p."AmountPerTick", p."IntervalSeconds",
                       COALESCE(p."CreditedThrough", s."ProductionStartedAt") AS since,
                       floor(extract(epoch FROM (
                           {now} - COALESCE(p."CreditedThrough", s."ProductionStartedAt")
                       )) / p."IntervalSeconds")::bigint AS ticks
                FROM "SettlementProduction" p JOIN "Settlements" s ON s."Id" = p."SettlementId"
                WHERE s."OwnerPlayFabId" IS NOT NULL AND p."AmountPerTick" > 0
            ), progress AS (
                UPDATE "SettlementProduction" p
                SET "CreditedThrough" = d.since + (d.ticks * d."IntervalSeconds") * interval '1 second'
                FROM due d
                WHERE p."SettlementId" = d."SettlementId"
                  AND p."ResourceDefinitionId" = d."ResourceDefinitionId" AND d.ticks > 0
                RETURNING d."OwnerPlayFabId", d."ResourceDefinitionId", d.ticks * d."AmountPerTick" AS amount
            ), wallets AS (
                INSERT INTO "PlayerResources" ("PlayFabId", "ResourceDefinitionId", "Amount")
                SELECT "OwnerPlayFabId", "ResourceDefinitionId", amount FROM progress
                ON CONFLICT ("PlayFabId", "ResourceDefinitionId") DO UPDATE
                SET "Amount" = "PlayerResources"."Amount" + EXCLUDED."Amount"
                RETURNING "PlayFabId"
            )
            SELECT DISTINCT "PlayFabId" AS "Value" FROM wallets
            """).ToListAsync(cancellationToken);
}
