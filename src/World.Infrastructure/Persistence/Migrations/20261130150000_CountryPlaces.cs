using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace StrikeSector.World.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WorldDbContext))]
[Migration("20261130150000_CountryPlaces")]
public sealed class CountryPlaces : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "CountryPlaces", columns: table => new
        {
            Country = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
            SourceId = table.Column<long>(type: "bigint", nullable: false),
            Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
            Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
            Latitude = table.Column<double>(type: "double precision", nullable: false),
            Longitude = table.Column<double>(type: "double precision", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_CountryPlaces", x => new { x.Country, x.SourceId }));
        migrationBuilder.CreateIndex(name: "IX_CountryPlaces_Country_Kind", table: "CountryPlaces", columns: new[] { "Country", "Kind" });
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("CountryPlaces");
}
