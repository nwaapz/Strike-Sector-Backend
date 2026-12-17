using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261217120000_BotHeadquarterInitialUnits")]
public sealed class BotHeadquarterInitialUnits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GameSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                BotHeadquarterInitialUnitCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 10)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GameSettings", x => x.Id);
                table.CheckConstraint("CK_WorldGameSettings_BotHeadquarterInitialUnitCount", "\"BotHeadquarterInitialUnitCount\" >= 0");
            });
        migrationBuilder.InsertData(
            table: "GameSettings",
            columns: new[] { "Id", "BotHeadquarterInitialUnitCount" },
            values: new object[] { 1, 10 });
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("GameSettings");
}
