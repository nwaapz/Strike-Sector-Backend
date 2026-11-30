using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261130140000_Settlements")]
public sealed class Settlements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "WorldMaps" ADD COLUMN "WorldState" jsonb;
            ALTER TABLE "PlayerResources" ALTER COLUMN "Amount" TYPE bigint;
            CREATE TABLE "Settlements" (
                "Id" uuid PRIMARY KEY,
                "Name" varchar(128) NOT NULL,
                "X" integer NOT NULL,
                "Y" integer NOT NULL,
                "OwnerPlayFabId" varchar(64) REFERENCES "Players" ("PlayFabId") ON DELETE SET NULL,
                "ProductionStartedAt" timestamptz
            );
            CREATE UNIQUE INDEX "IX_Settlements_X_Y" ON "Settlements" ("X", "Y");
            CREATE UNIQUE INDEX "IX_Settlements_OwnerPlayFabId" ON "Settlements" ("OwnerPlayFabId");

            CREATE TABLE "SettlementProduction" (
                "SettlementId" uuid NOT NULL REFERENCES "Settlements" ("Id") ON DELETE CASCADE,
                "ResourceDefinitionId" uuid NOT NULL REFERENCES "ResourceDefinitions" ("Id") ON DELETE CASCADE,
                "AmountPerTick" integer NOT NULL,
                "IntervalSeconds" integer NOT NULL,
                "CreditedThrough" timestamptz,
                PRIMARY KEY ("SettlementId", "ResourceDefinitionId"),
                CONSTRAINT "CK_SettlementProduction_Amount" CHECK ("AmountPerTick" >= 0),
                CONSTRAINT "CK_SettlementProduction_Interval" CHECK ("IntervalSeconds" > 0)
            );
            CREATE INDEX "IX_SettlementProduction_ResourceDefinitionId"
                ON "SettlementProduction" ("ResourceDefinitionId");

            INSERT INTO "Settlements" ("Id", "Name", "X", "Y", "OwnerPlayFabId", "ProductionStartedAt")
            SELECT md5('legacy-settlement:' || "PlayFabId")::uuid,
                   format('HQ (%s, %s)', "X", "Y"), "X", "Y", "PlayFabId", CURRENT_TIMESTAMP
            FROM "Players";

            INSERT INTO "SettlementProduction"
                ("SettlementId", "ResourceDefinitionId", "AmountPerTick", "IntervalSeconds", "CreditedThrough")
            SELECT s."Id", r."Id", r."ProductionAmountPerTick", r."ProductionIntervalSeconds", s."ProductionStartedAt"
            FROM "Settlements" s CROSS JOIN "ResourceDefinitions" r
            WHERE r."ProductionIntervalSeconds" > 0 AND r."ProductionAmountPerTick" > 0;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("SettlementProduction");
        migrationBuilder.DropTable("Settlements");
        migrationBuilder.DropColumn("WorldState", "WorldMaps");
        migrationBuilder.Sql("""ALTER TABLE "PlayerResources" ALTER COLUMN "Amount" TYPE integer;""");
    }
}
