using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211061559_AddMedicalDeviceNotificationOutbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MedicalDeviceNotificationTransitions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                InventoryNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                NextInspectionDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IsCurrent = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDeviceNotificationTransitions", x => x.Id);
                table.ForeignKey(
                    name: "FK_MedicalDeviceNotificationTransitions_MedicalDevices_DeviceId",
                    column: x => x.DeviceId,
                    principalTable: "MedicalDevices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "MedicalDeviceNotificationDeliveries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TransitionId = table.Column<Guid>(type: "uuid", nullable: false),
                ProgramUserId = table.Column<Guid>(type: "uuid", nullable: false),
                AttemptCount = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LeaseExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ClaimId = table.Column<Guid>(type: "uuid", nullable: true),
                SentAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DiscardedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDeviceNotificationDeliveries", x => x.Id);
                table.ForeignKey(
                    name: "FK_MedicalDeviceNotificationDeliveries_MedicalDeviceNotificati~",
                    column: x => x.TransitionId,
                    principalTable: "MedicalDeviceNotificationTransitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDeviceNotificationDeliveries_NextAttemptAtUtc_LeaseE~",
            table: "MedicalDeviceNotificationDeliveries",
            columns: new[] { "NextAttemptAtUtc", "LeaseExpiresAtUtc", "SentAtUtc", "DiscardedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDeviceNotificationDeliveries_Transition_ProgramUser",
            table: "MedicalDeviceNotificationDeliveries",
            columns: new[] { "TransitionId", "ProgramUserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDeviceNotificationTransitions_DeviceId",
            table: "MedicalDeviceNotificationTransitions",
            column: "DeviceId",
            filter: "\"IsCurrent\" = TRUE");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MedicalDeviceNotificationDeliveries");

        migrationBuilder.DropTable(
            name: "MedicalDeviceNotificationTransitions");
    }
}
