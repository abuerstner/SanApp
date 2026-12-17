using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261217173500_AddVehicleTypeImages")]
public partial class AddVehicleTypeImages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImageContentType",
            table: "VehicleTypes",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "ImageData",
            table: "VehicleTypes",
            type: "bytea",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ImageContentType",
            table: "VehicleTypes");

        migrationBuilder.DropColumn(
            name: "ImageData",
            table: "VehicleTypes");
    }
}