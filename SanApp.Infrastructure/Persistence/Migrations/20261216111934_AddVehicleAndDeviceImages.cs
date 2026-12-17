using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216111934_AddVehicleAndDeviceImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImagePath",
            table: "VehicleTypes",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImageContentType",
            table: "Vehicles",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "ImageData",
            table: "Vehicles",
            type: "bytea",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImageContentType",
            table: "MedicalDevices",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "ImageData",
            table: "MedicalDevices",
            type: "bytea",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImagePath",
            table: "MedicalDeviceCategories",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.Sql("""
            INSERT INTO "MedicalDeviceCategories" ("Id", "ImagePath", "IsActive", "Name", "NormalizedName") VALUES
                ('21d2f2c6-53d7-4e16-9b20-000000000101', '/pictures/Absaugpumpe.jpeg', TRUE, 'Absaugpumpe', 'ABSAUGPUMPE'),
                ('21d2f2c6-53d7-4e16-9b20-000000000102', '/pictures/Beatmungsgerät.jpeg', TRUE, 'Beatmungsgerät', 'BEATMUNGSGERÄT'),
                ('21d2f2c6-53d7-4e16-9b20-000000000103', '/pictures/EKG.jpeg', TRUE, 'EKG/Defi', 'EKG/DEFI'),
                ('21d2f2c6-53d7-4e16-9b20-000000000104', '/pictures/Pulsoxy.jpeg', TRUE, 'Pulsoxi', 'PULSOXI')
            ON CONFLICT ("NormalizedName") DO UPDATE SET "ImagePath" = EXCLUDED."ImagePath";
            """);

        migrationBuilder.UpdateData(
            table: "VehicleTypes",
            keyColumn: "Id",
            keyValue: new Guid("21d2f2c6-53d7-4e16-9b20-000000000001"),
            column: "ImagePath",
            value: "/pictures/RTW.jpeg");

        migrationBuilder.UpdateData(
            table: "VehicleTypes",
            keyColumn: "Id",
            keyValue: new Guid("21d2f2c6-53d7-4e16-9b20-000000000002"),
            column: "ImagePath",
            value: "/pictures/KTW.jpeg");

        migrationBuilder.UpdateData(
            table: "VehicleTypes",
            keyColumn: "Id",
            keyValue: new Guid("21d2f2c6-53d7-4e16-9b20-000000000003"),
            column: "ImagePath",
            value: "/pictures/NotfallRTW.jpeg");

        migrationBuilder.UpdateData(
            table: "VehicleTypes",
            keyColumn: "Id",
            keyValue: new Guid("21d2f2c6-53d7-4e16-9b20-000000000004"),
            column: "ImagePath",
            value: "/pictures/NEF.jpeg");

        migrationBuilder.UpdateData(
            table: "VehicleTypes",
            keyColumn: "Id",
            keyValue: new Guid("21d2f2c6-53d7-4e16-9b20-000000000005"),
            column: "ImagePath",
            value: "/pictures/MTW.jpeg");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM "MedicalDeviceCategories" category
            WHERE category."Id" IN (
                '21d2f2c6-53d7-4e16-9b20-000000000101',
                '21d2f2c6-53d7-4e16-9b20-000000000102',
                '21d2f2c6-53d7-4e16-9b20-000000000103',
                '21d2f2c6-53d7-4e16-9b20-000000000104')
              AND NOT EXISTS (
                SELECT 1 FROM "MedicalDevices" device WHERE device."CategoryId" = category."Id");
            """);

        migrationBuilder.DropColumn(
            name: "ImagePath",
            table: "VehicleTypes");

        migrationBuilder.DropColumn(
            name: "ImageContentType",
            table: "Vehicles");

        migrationBuilder.DropColumn(
            name: "ImageData",
            table: "Vehicles");

        migrationBuilder.DropColumn(
            name: "ImageContentType",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "ImageData",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "ImagePath",
            table: "MedicalDeviceCategories");
    }
}
