using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorldPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Players",
                columns: table => new
                {
                    PlayFabId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    X = table.Column<int>(type: "integer", nullable: false),
                    Y = table.Column<int>(type: "integer", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Players", x => x.PlayFabId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Players_X_Y",
                table: "Players",
                columns: new[] { "X", "Y" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Players");
        }
    }
}
