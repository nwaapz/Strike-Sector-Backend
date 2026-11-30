using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MapStretch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "StretchX",
                table: "Bounds",
                type: "real",
                nullable: false,
                defaultValue: 1f);

            migrationBuilder.AddColumn<float>(
                name: "StretchY",
                table: "Bounds",
                type: "real",
                nullable: false,
                defaultValue: 1f);

            migrationBuilder.UpdateData(
                table: "Bounds",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "StretchX", "StretchY" },
                values: new object[] { 1f, 1f });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StretchX",
                table: "Bounds");

            migrationBuilder.DropColumn(
                name: "StretchY",
                table: "Bounds");
        }
    }
}
