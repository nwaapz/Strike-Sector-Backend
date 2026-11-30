using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OutsideBlackAndTerrainKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OutsideBlack",
                table: "WorldMaps",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OutsideBlack",
                table: "Bounds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<byte>(
                name: "Kind",
                table: "WorldMapPaints",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<byte>(
                name: "Kind",
                table: "TerrainPaints",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.UpdateData(
                table: "Bounds",
                keyColumn: "Id",
                keyValue: 1,
                column: "OutsideBlack",
                value: false);

            migrationBuilder.Sql("""
                UPDATE "TerrainPaints" SET "Kind" = CASE WHEN "IsLand" THEN 1 ELSE 0 END;
                UPDATE "WorldMapPaints" SET "Kind" = CASE WHEN "IsLand" THEN 1 ELSE 0 END;
                UPDATE "Bounds" SET "OutsideBlack" = TRUE WHERE "GeoId" = 'ukraine';
                UPDATE "WorldMaps" SET "OutsideBlack" = TRUE WHERE "GeoId" = 'ukraine';
                """);

            migrationBuilder.DropColumn(
                name: "IsLand",
                table: "WorldMapPaints");

            migrationBuilder.DropColumn(
                name: "IsLand",
                table: "TerrainPaints");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsLand",
                table: "WorldMapPaints",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLand",
                table: "TerrainPaints",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "TerrainPaints" SET "IsLand" = ("Kind" = 1);
                UPDATE "WorldMapPaints" SET "IsLand" = ("Kind" = 1);
                """);

            migrationBuilder.DropColumn(
                name: "OutsideBlack",
                table: "WorldMaps");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "WorldMapPaints");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "TerrainPaints");

            migrationBuilder.DropColumn(
                name: "OutsideBlack",
                table: "Bounds");
        }
    }
}
