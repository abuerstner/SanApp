using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221112611_RemoveVehicleMileageCapture : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VehicleMileageEntries");

        migrationBuilder.DropCheckConstraint(
            name: "CK_VehicleMaintenanceRecords_MileageAtRecord_NonNegative",
            table: "VehicleMaintenanceRecords");

        migrationBuilder.DropColumn(
            name: "MileageAtRecord",
            table: "VehicleMaintenanceRecords");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MileageAtRecord",
            table: "VehicleMaintenanceRecords",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "VehicleMileageEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Mileage = table.Column<int>(type: "integer", nullable: false),
                RecordedDate = table.Column<DateOnly>(type: "date", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false)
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

        migrationBuilder.AddCheckConstraint(
            name: "CK_VehicleMaintenanceRecords_MileageAtRecord_NonNegative",
            table: "VehicleMaintenanceRecords",
            sql: "\"MileageAtRecord\" >= 0");

        migrationBuilder.CreateIndex(
            name: "IX_VehicleMileageEntries_VehicleId_RecordedDate",
            table: "VehicleMileageEntries",
            columns: new[] { "VehicleId", "RecordedDate" });
    }
}
