using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261213080000_UnitGenerationTime")]
public partial class UnitGenerationTime : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("GenerationSeconds", "ClanUnits", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<DateTimeOffset>("DueAt", "UnitBuildOrders", nullable: true);
        migrationBuilder.Sql("""CREATE INDEX "IX_UnitBuildOrders_Pending" ON "UnitBuildOrders" ("DueAt") WHERE "DueAt" IS NOT NULL""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("DueAt", "UnitBuildOrders");
        migrationBuilder.DropColumn("GenerationSeconds", "ClanUnits");
    }
}
