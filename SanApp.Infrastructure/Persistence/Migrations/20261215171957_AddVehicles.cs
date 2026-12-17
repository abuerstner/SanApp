using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215171957_AddVehicles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VehicleSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                WarningMonths = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VehicleSettings", x => x.Id);
                table.CheckConstraint("CK_VehicleSettings_Singleton", "\"Id\" = 1");
                table.CheckConstraint("CK_VehicleSettings_WarningMonths_NonNegative", "\"WarningMonths\" >= 0");
            });

        migrationBuilder.CreateTable(
            name: "VehicleTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VehicleTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Vehicles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LicensePlate = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                NormalizedLicensePlate = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                RadioCallSign = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                VehicleTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                Manufacturer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Model = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                YearOfManufactureOrRegistration = table.Column<int>(type: "integer", nullable: false),
                CurrentMileage = table.Column<int>(type: "integer", nullable: false),
                NextTechnicalInspectionDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                NextMaintenanceDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                IsManuallyLocked = table.Column<bool>(type: "boolean", nullable: false),
                ManualLockReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                IsDecommissioned = table.Column<bool>(type: "boolean", nullable: false),
                DecommissionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vehicles", x => x.Id);
                table.CheckConstraint("CK_Vehicles_CurrentMileage_NonNegative", "\"CurrentMileage\" >= 0");
                table.CheckConstraint("CK_Vehicles_YearOfManufactureOrRegistration_Valid", "\"YearOfManufactureOrRegistration\" >= 1886");
                table.ForeignKey(
                    name: "FK_Vehicles_VehicleTypes_VehicleTypeId",
                    column: x => x.VehicleTypeId,
                    principalTable: "VehicleTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VehicleMaintenanceRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                PerformedDate = table.Column<DateOnly>(type: "date", nullable: false),
                Workshop = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                MileageAtRecord = table.Column<int>(type: "integer", nullable: false),
                OutcomeAndNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                NextDueDate = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VehicleMaintenanceRecords", x => x.Id);
                table.CheckConstraint("CK_VehicleMaintenanceRecords_MileageAtRecord_NonNegative", "\"MileageAtRecord\" >= 0");
                table.ForeignKey(
                    name: "FK_VehicleMaintenanceRecords_Vehicles_VehicleId",
                    column: x => x.VehicleId,
                    principalTable: "Vehicles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "VehicleMileageEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                RecordedDate = table.Column<DateOnly>(type: "date", nullable: false),
                Mileage = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VehicleMileageEntries", x => x.Id);
                table.CheckConstraint("CK_VehicleMileageEntries_Mileage_NonNegative", "\"Mileage\" >= 0");
                table.ForeignKey(
                    name: "FK_VehicleMileageEntries_Vehicles_VehicleId",
                    column: x => x.VehicleId,
                    principalTable: "Vehicles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "VehicleSettings",
            columns: new[] { "Id", "WarningMonths" },
            values: new object[] { 1, 2 });

        migrationBuilder.InsertData(
            table: "VehicleTypes",
            columns: new[] { "Id", "IsActive", "Name", "NormalizedName" },
            values: new object[,]
            {
                { new Guid("21d2f2c6-53d7-4e16-9b20-000000000001"), true, "RTW", "RTW" },
                { new Guid("21d2f2c6-53d7-4e16-9b20-000000000002"), true, "KTW", "KTW" },
                { new Guid("21d2f2c6-53d7-4e16-9b20-000000000003"), true, "NotfallKTW", "NOTFALLKTW" },
                { new Guid("21d2f2c6-53d7-4e16-9b20-000000000004"), true, "NEF", "NEF" },
                { new Guid("21d2f2c6-53d7-4e16-9b20-000000000005"), true, "Mannschaftstransportwagen", "MANNSCHAFTSTRANSPORTWAGEN" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_VehicleMaintenanceRecords_VehicleId_PerformedDate",
            table: "VehicleMaintenanceRecords",
            columns: new[] { "VehicleId", "PerformedDate" });

        migrationBuilder.CreateIndex(
            name: "IX_VehicleMileageEntries_VehicleId_RecordedDate",
            table: "VehicleMileageEntries",
            columns: new[] { "VehicleId", "RecordedDate" });

        migrationBuilder.CreateIndex(
            name: "IX_Vehicles_NormalizedLicensePlate",
            table: "Vehicles",
            column: "NormalizedLicensePlate",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vehicles_VehicleTypeId",
            table: "Vehicles",
            column: "VehicleTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_VehicleTypes_NormalizedName",
            table: "VehicleTypes",
            column: "NormalizedName",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VehicleMaintenanceRecords");

        migrationBuilder.DropTable(
            name: "VehicleMileageEntries");

        migrationBuilder.DropTable(
            name: "VehicleSettings");

        migrationBuilder.DropTable(
            name: "Vehicles");

        migrationBuilder.DropTable(
            name: "VehicleTypes");
    }
}
