using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StrikeSector.World.Infrastructure.Persistence;

#nullable disable

namespace World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261212130000_ClanUnitDisplayNames")]
public partial class ClanUnitDisplayNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DisplayName",
            table: "ClanUnits",
            type: "character varying(80)",
            maxLength: 80,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("UPDATE \"ClanUnits\" SET \"DisplayName\" = \"Id\" WHERE \"DisplayName\" = '';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DisplayName",
            table: "ClanUnits");
    }
}
