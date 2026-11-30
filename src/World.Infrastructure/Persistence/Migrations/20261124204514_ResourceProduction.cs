using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResourceProduction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastProductionAt",
                table: "ResourceDefinitions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductionAmountPerTick",
                table: "ResourceDefinitions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "ProductionIntervalSeconds",
                table: "ResourceDefinitions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastProductionAt",
                table: "ResourceDefinitions");

            migrationBuilder.DropColumn(
                name: "ProductionAmountPerTick",
                table: "ResourceDefinitions");

            migrationBuilder.DropColumn(
                name: "ProductionIntervalSeconds",
                table: "ResourceDefinitions");
        }
    }
}
