using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261202120000_TravelSettings")]
public sealed class TravelSettingsMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: "TravelSettings",
        columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false),
            SecondsPerHex = table.Column<int>(type: "integer", nullable: false)
        },
        constraints: table => table.PrimaryKey("PK_TravelSettings", x => x.Id));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("TravelSettings");
}
