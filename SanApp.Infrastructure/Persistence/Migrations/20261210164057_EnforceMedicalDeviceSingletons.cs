using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210164057_EnforceMedicalDeviceSingletons : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddCheckConstraint(
            name: "CK_MedicalDeviceStatusSyncStates_Singleton",
            table: "MedicalDeviceStatusSyncStates",
            sql: "\"Id\" = 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_MedicalDeviceSettings_Singleton",
            table: "MedicalDeviceSettings",
            sql: "\"Id\" = 1");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_MedicalDeviceStatusSyncStates_Singleton",
            table: "MedicalDeviceStatusSyncStates");

        migrationBuilder.DropCheckConstraint(
            name: "CK_MedicalDeviceSettings_Singleton",
            table: "MedicalDeviceSettings");
    }
}
