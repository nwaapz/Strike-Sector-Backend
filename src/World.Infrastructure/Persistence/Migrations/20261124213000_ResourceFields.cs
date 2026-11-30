using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(WorldDbContext))]
    [Migration("20261124213000_ResourceFields")]
    public partial class ResourceFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PaintDigit",
                table: "ResourceDefinitions",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceDefinitions_PaintDigit",
                table: "ResourceDefinitions",
                column: "PaintDigit",
                unique: true,
                filter: "\"PaintDigit\" IS NOT NULL");

            migrationBuilder.CreateTable(
                name: "ResourceFields",
                columns: table => new
                {
                    X = table.Column<int>(type: "integer", nullable: false),
                    Y = table.Column<int>(type: "integer", nullable: false),
                    ResourceDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceFields", x => new { x.X, x.Y });
                    table.ForeignKey(
                        name: "FK_ResourceFields_ResourceDefinitions_ResourceDefinitionId",
                        column: x => x.ResourceDefinitionId,
                        principalTable: "ResourceDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceFields_ResourceDefinitionId",
                table: "ResourceFields",
                column: "ResourceDefinitionId");

            migrationBuilder.CreateTable(
                name: "WorldMapResourceFields",
                columns: table => new
                {
                    MapId = table.Column<Guid>(type: "uuid", nullable: false),
                    X = table.Column<int>(type: "integer", nullable: false),
                    Y = table.Column<int>(type: "integer", nullable: false),
                    ResourceDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorldMapResourceFields", x => new { x.MapId, x.X, x.Y });
                    table.ForeignKey(
                        name: "FK_WorldMapResourceFields_WorldMaps_MapId",
                        column: x => x.MapId,
                        principalTable: "WorldMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WorldMapResourceFields_ResourceDefinitions_ResourceDefinitionId",
                        column: x => x.ResourceDefinitionId,
                        principalTable: "ResourceDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorldMapResourceFields_ResourceDefinitionId",
                table: "WorldMapResourceFields",
                column: "ResourceDefinitionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceFields");

            migrationBuilder.DropTable(
                name: "WorldMapResourceFields");

            migrationBuilder.DropIndex(
                name: "IX_ResourceDefinitions_PaintDigit",
                table: "ResourceDefinitions");

            migrationBuilder.DropColumn(
                name: "PaintDigit",
                table: "ResourceDefinitions");
        }
    }
}
