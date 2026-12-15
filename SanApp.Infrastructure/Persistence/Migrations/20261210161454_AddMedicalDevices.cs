using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210161454_AddMedicalDevices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MedicalDevices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InventoryNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedInventoryNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Manufacturer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Model = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                AcquisitionOrCommissioningDate = table.Column<DateOnly>(type: "date", nullable: false),
                LocationAssignmentType = table.Column<string>(type: "text", nullable: false),
                LocationLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LocationReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                InspectionIntervalMonths = table.Column<int>(type: "integer", nullable: false),
                NextInspectionDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                IsManuallyLocked = table.Column<bool>(type: "boolean", nullable: false),
                IsInspectionLocked = table.Column<bool>(type: "boolean", nullable: false),
                IsDecommissioned = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDevices", x => x.Id);
                table.CheckConstraint("CK_MedicalDevices_InspectionIntervalMonths_Positive", "\"InspectionIntervalMonths\" > 0");
            });

        migrationBuilder.CreateTable(
            name: "MedicalDeviceSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                WarningMonths = table.Column<int>(type: "integer", nullable: false),
                DefaultInspectionIntervalMonths = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDeviceSettings", x => x.Id);
                table.CheckConstraint("CK_MedicalDeviceSettings_DefaultInspectionIntervalMonths_Posit~", "\"DefaultInspectionIntervalMonths\" > 0");
                table.CheckConstraint("CK_MedicalDeviceSettings_WarningMonths_NonNegative", "\"WarningMonths\" >= 0");
            });

        migrationBuilder.CreateTable(
            name: "DeviceInspections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MedicalDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                InspectionDate = table.Column<DateOnly>(type: "date", nullable: false),
                InspectorOrOrganization = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Outcome = table.Column<string>(type: "text", nullable: false),
                InspectionTypeAndNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                NextInspectionDueDate = table.Column<DateOnly>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeviceInspections", x => x.Id);
                table.ForeignKey(
                    name: "FK_DeviceInspections_MedicalDevices_MedicalDeviceId",
                    column: x => x.MedicalDeviceId,
                    principalTable: "MedicalDevices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "MedicalDeviceSettings",
            columns: new[] { "Id", "DefaultInspectionIntervalMonths", "WarningMonths" },
            values: new object[] { 1, 12, 2 });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceInspections_MedicalDeviceId_InspectionDate",
            table: "DeviceInspections",
            columns: new[] { "MedicalDeviceId", "InspectionDate" });

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDevices_NormalizedInventoryNumber",
            table: "MedicalDevices",
            column: "NormalizedInventoryNumber",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DeviceInspections");

        migrationBuilder.DropTable(
            name: "MedicalDeviceSettings");

        migrationBuilder.DropTable(
            name: "MedicalDevices");
    }
}
