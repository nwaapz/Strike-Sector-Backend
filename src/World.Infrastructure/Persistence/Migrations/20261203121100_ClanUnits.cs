using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClanUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClanUnits",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ClanId = table.Column<Guid>(type: "uuid", nullable: false),
                    InitialSecondsPerHex = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    IsAir = table.Column<bool>(type: "boolean", nullable: false),
                    IsGround = table.Column<bool>(type: "boolean", nullable: false),
                    IsWater = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClanUnits", x => x.Id);
                    table.CheckConstraint("CK_ClanUnits_Movement", "\"IsAir\" OR \"IsGround\" OR \"IsWater\"");
                    table.CheckConstraint("CK_ClanUnits_TravelTime", "\"InitialSecondsPerHex\" > 0");
                    table.ForeignKey(
                        name: "FK_ClanUnits_UnitClans_ClanId",
                        column: x => x.ClanId,
                        principalTable: "UnitClans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClanUnits_ClanId",
                table: "ClanUnits",
                column: "ClanId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClanUnits");
        }
    }
}
