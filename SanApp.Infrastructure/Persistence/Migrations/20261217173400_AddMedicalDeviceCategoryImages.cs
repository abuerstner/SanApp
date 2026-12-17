using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261217173400_AddMedicalDeviceCategoryImages")]
public partial class AddMedicalDeviceCategoryImages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImageContentType",
            table: "MedicalDeviceCategories",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "ImageData",
            table: "MedicalDeviceCategories",
            type: "bytea",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ImageContentType",
            table: "MedicalDeviceCategories");

        migrationBuilder.DropColumn(
            name: "ImageData",
            table: "MedicalDeviceCategories");
    }
}