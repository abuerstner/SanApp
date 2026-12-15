using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210163102_AddNormalizedMedicalDeviceSearchFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "NormalizedCategory",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedLocationLabel",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedManufacturer",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedModel",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedSerialNumber",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""
            UPDATE "MedicalDevices"
            SET "NormalizedCategory" = UPPER("Category"),
                "NormalizedLocationLabel" = UPPER("LocationLabel"),
                "NormalizedManufacturer" = UPPER("Manufacturer"),
                "NormalizedModel" = UPPER("Model"),
                "NormalizedSerialNumber" = UPPER("SerialNumber");
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "NormalizedCategory",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "NormalizedLocationLabel",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "NormalizedManufacturer",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "NormalizedModel",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "NormalizedSerialNumber",
            table: "MedicalDevices");
    }
}
