using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261201180000_PlayerSpawnSettings")]
public sealed class PlayerSpawnSettingsMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: "PlayerSpawnSettings",
        columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false),
            StartingCityId = table.Column<Guid>(type: "uuid", nullable: false)
        },
        constraints: table => table.PrimaryKey("PK_PlayerSpawnSettings", x => x.Id));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("PlayerSpawnSettings");
}
