using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261211120000_BotProductionRanges")]
public partial class BotProductionRanges : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ProductionMinimumAmountPerTick",
            table: "ResourceDefinitions",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<int>(
            name: "ProductionMaximumAmountPerTick",
            table: "ResourceDefinitions",
            type: "integer",
            nullable: false,
            defaultValue: 1);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ProductionMinimumAmountPerTick", table: "ResourceDefinitions");
        migrationBuilder.DropColumn(name: "ProductionMaximumAmountPerTick", table: "ResourceDefinitions");
    }
}
