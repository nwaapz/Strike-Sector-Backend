using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InlandWater : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "InlandWater",
                table: "WorldMaps",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "InlandWater",
                table: "Bounds",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.UpdateData(
                table: "Bounds",
                keyColumn: "Id",
                keyValue: 1,
                column: "InlandWater",
                value: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InlandWater",
                table: "WorldMaps");

            migrationBuilder.DropColumn(
                name: "InlandWater",
                table: "Bounds");
        }
    }
}
