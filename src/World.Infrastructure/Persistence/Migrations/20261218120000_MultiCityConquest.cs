using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261218120000_MultiCityConquest")]
public sealed class MultiCityConquest : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Settlements_OwnerPlayFabId";
            CREATE INDEX "IX_Settlements_OwnerPlayFabId" ON "Settlements" ("OwnerPlayFabId");
            ALTER TABLE "Settlements" ADD COLUMN "DefenderCount" integer;
            ALTER TABLE "Settlements" ADD CONSTRAINT "CK_Settlements_DefenderCount"
                CHECK ("DefenderCount" IS NULL OR "DefenderCount" >= 0);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Settlements" DROP CONSTRAINT "CK_Settlements_DefenderCount";
            ALTER TABLE "Settlements" DROP COLUMN "DefenderCount";
            DROP INDEX IF EXISTS "IX_Settlements_OwnerPlayFabId";
            CREATE UNIQUE INDEX "IX_Settlements_OwnerPlayFabId" ON "Settlements" ("OwnerPlayFabId");
            """);
    }
}
