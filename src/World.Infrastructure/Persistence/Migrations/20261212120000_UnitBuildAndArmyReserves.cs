using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261212120000_UnitBuildAndArmyReserves")]
public partial class UnitBuildAndArmyReserves : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ClanUnitCosts",
            columns: table => new
            {
                UnitId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ResourceDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClanUnitCosts", x => new { x.UnitId, x.ResourceDefinitionId });
                table.CheckConstraint("CK_ClanUnitCosts_Amount", "\"Amount\" >= 0");
                table.ForeignKey("FK_ClanUnitCosts_ClanUnits_UnitId", x => x.UnitId, "ClanUnits", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_ClanUnitCosts_ResourceDefinitions_ResourceDefinitionId", x => x.ResourceDefinitionId, "ResourceDefinitions", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlayerUnits",
            columns: table => new
            {
                PlayFabId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Amount = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerUnits", x => new { x.PlayFabId, x.UnitId });
                table.CheckConstraint("CK_PlayerUnits_Amount", "\"Amount\" >= 0");
                table.ForeignKey("FK_PlayerUnits_ClanUnits_UnitId", x => x.UnitId, "ClanUnits", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_PlayerUnits_Players_PlayFabId", x => x.PlayFabId, "Players", "PlayFabId", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ArmyUnitReservations",
            columns: table => new
            {
                Token = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayFabId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Amount = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ArmyUnitReservations", x => new { x.Token, x.PlayFabId, x.UnitId });
                table.ForeignKey("FK_ArmyUnitReservations_ClanUnits_UnitId", x => x.UnitId, "ClanUnits", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_ArmyUnitReservations_Players_PlayFabId", x => x.PlayFabId, "Players", "PlayFabId", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UnitBuildOrders",
            columns: table => new
            {
                OrderId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayFabId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                AmountBuilt = table.Column<int>(type: "integer", nullable: false),
                ReadyAmount = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UnitBuildOrders", x => x.OrderId);
                table.ForeignKey("FK_UnitBuildOrders_ClanUnits_UnitId", x => x.UnitId, "ClanUnits", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_UnitBuildOrders_Players_PlayFabId", x => x.PlayFabId, "Players", "PlayFabId", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_ClanUnitCosts_ResourceDefinitionId", table: "ClanUnitCosts", column: "ResourceDefinitionId");
        migrationBuilder.CreateIndex(name: "IX_PlayerUnits_UnitId", table: "PlayerUnits", column: "UnitId");
        migrationBuilder.CreateIndex(name: "IX_ArmyUnitReservations_PlayFabId", table: "ArmyUnitReservations", column: "PlayFabId");
        migrationBuilder.CreateIndex(name: "IX_ArmyUnitReservations_UnitId", table: "ArmyUnitReservations", column: "UnitId");
        migrationBuilder.CreateIndex(name: "IX_UnitBuildOrders_PlayFabId", table: "UnitBuildOrders", column: "PlayFabId");
        migrationBuilder.CreateIndex(name: "IX_UnitBuildOrders_UnitId", table: "UnitBuildOrders", column: "UnitId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ArmyUnitReservations");
        migrationBuilder.DropTable(name: "UnitBuildOrders");
        migrationBuilder.DropTable(name: "ClanUnitCosts");
        migrationBuilder.DropTable(name: "PlayerUnits");
    }
}
