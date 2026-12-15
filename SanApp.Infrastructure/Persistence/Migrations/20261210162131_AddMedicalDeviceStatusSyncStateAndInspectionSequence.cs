using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210162131_AddMedicalDeviceStatusSyncStateAndInspectionSequence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Sequence",
            table: "DeviceInspections",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.Sql("""
            UPDATE "DeviceInspections" AS inspection
            SET "Sequence" = numbered.sequence
            FROM (
                SELECT "Id", ROW_NUMBER() OVER (
                    PARTITION BY "MedicalDeviceId" ORDER BY "InspectionDate", "Id") AS sequence
                FROM "DeviceInspections"
            ) AS numbered
            WHERE inspection."Id" = numbered."Id";
            """);

        migrationBuilder.CreateTable(
            name: "MedicalDeviceStatusSyncStates",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                LastSynchronizedDate = table.Column<DateOnly>(type: "date", nullable: true),
                WarningMonths = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDeviceStatusSyncStates", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "MedicalDeviceStatusSyncStates",
            columns: new[] { "Id", "LastSynchronizedDate", "WarningMonths" },
            values: new object[] { 1, null, null });

        migrationBuilder.CreateIndex(
            name: "IX_DeviceInspections_MedicalDeviceId_Sequence",
            table: "DeviceInspections",
            columns: new[] { "MedicalDeviceId", "Sequence" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MedicalDeviceStatusSyncStates");

        migrationBuilder.DropIndex(
            name: "IX_DeviceInspections_MedicalDeviceId_Sequence",
            table: "DeviceInspections");

        migrationBuilder.DropColumn(
            name: "Sequence",
            table: "DeviceInspections");
    }
}
