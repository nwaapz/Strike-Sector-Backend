using Microsoft.EntityFrameworkCore;
using StrikeSector.World.Infrastructure.Persistence;

namespace StrikeSector.World.Infrastructure.Map;

internal static class WorldSaveState
{
    // Parents precede dependents so restoration also works with immediate foreign keys.
    private static readonly string[] Tables =
        ["ResourceDefinitions", "Players", "PlayerUnits", "UnitBuildOrders", "ArmyUnitReservations", "Tiles", "Stations", "ScheduledEvents", "PlayerResources",
         "Settlements", "SettlementProduction"];

    public static async Task<string> CaptureAsync(WorldDbContext db, CancellationToken ct)
    {
        var entries = string.Join(", ", Tables.Select(table =>
            $"""'{table}', (SELECT COALESCE(jsonb_agg(to_jsonb(t)), '[]'::jsonb) FROM "{table}" t)"""));
        var sql = $"""SELECT jsonb_build_object('CapturedAt', statement_timestamp(), {entries})::text AS "Value" """;
        return (await db.Database.SqlQueryRaw<string>(sql).ToListAsync(ct)).Single();
    }

    public static async Task RestoreAsync(WorldDbContext db, string state, CancellationToken ct)
    {
        foreach (var table in Tables.Reverse().Where(table => table != "ResourceDefinitions"))
        {
            // Table identifiers come exclusively from the fixed list above.
            var delete = $"""DELETE FROM "{table}" """;
            await db.Database.ExecuteSqlRawAsync(delete, ct);
        }

        // Keep catalog entries referenced by other saved maps and restore saved definitions.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ResourceDefinitions"
            SELECT * FROM jsonb_populate_recordset(NULL::"ResourceDefinitions", ({state}::jsonb)->'ResourceDefinitions')
            ON CONFLICT ("Id") DO UPDATE SET
                "Name" = EXCLUDED."Name", "IconPath" = EXCLUDED."IconPath",
                "InitialAmount" = EXCLUDED."InitialAmount", "SortOrder" = EXCLUDED."SortOrder",
                "ProductionIntervalSeconds" = EXCLUDED."ProductionIntervalSeconds",
                "ProductionAmountPerTick" = EXCLUDED."ProductionAmountPerTick",
                "LastProductionAt" = EXCLUDED."LastProductionAt"
            """, ct);
        foreach (var table in Tables.Where(table => table != "ResourceDefinitions"))
        {
            var sql = $$"""INSERT INTO "{{table}}" SELECT * FROM jsonb_populate_recordset(NULL::"{{table}}", ({0}::jsonb)->'{{table}}')""";
            await db.Database.ExecuteSqlRawAsync(sql, [state], ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "SettlementProduction" SET "CreditedThrough" = "CreditedThrough" +
                (statement_timestamp() - (({state}::jsonb)->>'CapturedAt')::timestamptz);
            UPDATE "Settlements" SET "ProductionStartedAt" = "ProductionStartedAt" +
                (statement_timestamp() - (({state}::jsonb)->>'CapturedAt')::timestamptz);
            """, ct);
    }
}
