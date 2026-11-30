using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlayerResources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerResources",
                columns: table => new
                {
                    PlayFabId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ResourceDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerResources", x => new { x.PlayFabId, x.ResourceDefinitionId });
                    table.ForeignKey(
                        name: "FK_PlayerResources_Players_PlayFabId",
                        column: x => x.PlayFabId,
                        principalTable: "Players",
                        principalColumn: "PlayFabId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerResources_ResourceDefinitions_ResourceDefinitionId",
                        column: x => x.ResourceDefinitionId,
                        principalTable: "ResourceDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerResources_ResourceDefinitionId",
                table: "PlayerResources",
                column: "ResourceDefinitionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerResources");
        }
    }
}
