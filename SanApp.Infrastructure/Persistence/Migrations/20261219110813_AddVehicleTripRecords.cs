using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261219110813_AddVehicleTripRecords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VehicleTripRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndMileage = table.Column<int>(type: "integer", nullable: false),
                Driver = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VehicleTripRecords", x => x.Id);
                table.CheckConstraint("CK_VehicleTripRecords_EndAfterStart", "\"EndedAt\" > \"StartedAt\"");
                table.CheckConstraint("CK_VehicleTripRecords_EndMileage_NonNegative", "\"EndMileage\" >= 0");
                table.ForeignKey(
                    name: "FK_VehicleTripRecords_Vehicles_VehicleId",
                    column: x => x.VehicleId,
                    principalTable: "Vehicles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VehicleTripRecords_VehicleId_StartedAt",
            table: "VehicleTripRecords",
            columns: new[] { "VehicleId", "StartedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VehicleTripRecords");
    }
}
