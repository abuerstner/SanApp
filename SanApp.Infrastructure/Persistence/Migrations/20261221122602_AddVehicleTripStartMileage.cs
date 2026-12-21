using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221122602_AddVehicleTripStartMileage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "StartMileage",
            table: "VehicleTripRecords",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.Sql(
            """
            UPDATE "VehicleTripRecords" AS trip
            SET "StartMileage" = COALESCE(
                (
                    SELECT previous."EndMileage"
                    FROM "VehicleTripRecords" AS previous
                    WHERE previous."VehicleId" = trip."VehicleId"
                        AND (previous."EndedAt", previous."StartedAt") < (trip."EndedAt", trip."StartedAt")
                    ORDER BY previous."EndedAt" DESC, previous."StartedAt" DESC
                    LIMIT 1
                ),
                0);

            ALTER TABLE "VehicleTripRecords" ALTER COLUMN "StartMileage" DROP DEFAULT;
            """);

        migrationBuilder.AddCheckConstraint(
            name: "CK_VehicleTripRecords_StartMileage_NonNegative",
            table: "VehicleTripRecords",
            sql: "\"StartMileage\" >= 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_VehicleTripRecords_StartMileage_NonNegative",
            table: "VehicleTripRecords");

        migrationBuilder.DropColumn(
            name: "StartMileage",
            table: "VehicleTripRecords");
    }
}
