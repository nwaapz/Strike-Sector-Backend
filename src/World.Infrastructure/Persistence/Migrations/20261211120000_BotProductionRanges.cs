using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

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
