using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NamedWorldMaps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorldMaps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MinX = table.Column<int>(type: "integer", nullable: false),
                    MinY = table.Column<int>(type: "integer", nullable: false),
                    MaxX = table.Column<int>(type: "integer", nullable: false),
                    MaxY = table.Column<int>(type: "integer", nullable: false),
                    StretchX = table.Column<float>(type: "real", nullable: false),
                    StretchY = table.Column<float>(type: "real", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorldMaps", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorldMapPaints",
                columns: table => new
                {
                    MapId = table.Column<Guid>(type: "uuid", nullable: false),
                    X = table.Column<int>(type: "integer", nullable: false),
                    Y = table.Column<int>(type: "integer", nullable: false),
                    IsLand = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorldMapPaints", x => new { x.MapId, x.X, x.Y });
                    table.ForeignKey(
                        name: "FK_WorldMapPaints_WorldMaps_MapId",
                        column: x => x.MapId,
                        principalTable: "WorldMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorldMaps_NormalizedName",
                table: "WorldMaps",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorldMapPaints");

            migrationBuilder.DropTable(
                name: "WorldMaps");
        }
    }
}
