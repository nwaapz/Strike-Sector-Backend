using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261213090000_SerialUnitQueue")]
public partial class SerialUnitQueue : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("Remaining", "UnitBuildOrders", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>("SecondsPerUnit", "UnitBuildOrders", nullable: false, defaultValue: 0);
        migrationBuilder.Sql("""
            WITH RECURSIVE pending AS (
                SELECT "OrderId", "CreatedAt", "AmountBuilt", "PlayFabId", "UnitId",
                    round(extract(epoch FROM ("DueAt" - "CreatedAt")) / "AmountBuilt")::int AS seconds,
                    row_number() OVER (PARTITION BY "PlayFabId", "UnitId" ORDER BY "CreatedAt", "OrderId") AS n
                FROM "UnitBuildOrders" WHERE "DueAt" IS NOT NULL
            ), queue AS (
                SELECT p.*, p."CreatedAt" AS start_at FROM pending p WHERE n = 1
                UNION ALL
                SELECT p.*, greatest(p."CreatedAt", q.start_at + (q.seconds::bigint * q."AmountBuilt") * interval '1 second')
                FROM queue q JOIN pending p ON p."PlayFabId" = q."PlayFabId" AND p."UnitId" = q."UnitId" AND p.n = q.n + 1
            )
            UPDATE "UnitBuildOrders" o SET "DueAt" = q.start_at + q.seconds * interval '1 second',
                "Remaining" = q."AmountBuilt", "SecondsPerUnit" = q.seconds
            FROM queue q WHERE o."OrderId" = q."OrderId"
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Older workers credit AmountBuilt in full. Only roll back after partial orders finish.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM "UnitBuildOrders" WHERE "DueAt" IS NOT NULL AND "Remaining" <> "AmountBuilt")
                THEN RAISE EXCEPTION 'Finish partially produced orders before rolling back the unit queue'; END IF;
            END $$;
            UPDATE "UnitBuildOrders" SET "DueAt" = "DueAt" + (("Remaining" - 1)::bigint * "SecondsPerUnit") * interval '1 second'
            WHERE "DueAt" IS NOT NULL;
            """);
        migrationBuilder.DropColumn("Remaining", "UnitBuildOrders");
        migrationBuilder.DropColumn("SecondsPerUnit", "UnitBuildOrders");
    }
}
