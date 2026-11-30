using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorldGeoId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GeoId",
                table: "WorldMaps",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "eurasia");

            migrationBuilder.AddColumn<string>(
                name: "GeoId",
                table: "Bounds",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "eurasia");

            migrationBuilder.UpdateData(
                table: "Bounds",
                keyColumn: "Id",
                keyValue: 1,
                column: "GeoId",
                value: "eurasia");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GeoId",
                table: "WorldMaps");

            migrationBuilder.DropColumn(
                name: "GeoId",
                table: "Bounds");
        }
    }
}
