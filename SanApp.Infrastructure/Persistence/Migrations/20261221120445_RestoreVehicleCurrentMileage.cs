using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221120445_RestoreVehicleCurrentMileage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF NOT EXISTS (
                    SELECT 1
                    FROM information_schema.columns
                    WHERE table_schema = current_schema()
                        AND table_name = 'Vehicles'
                        AND column_name = 'CurrentMileage'
                ) THEN
                    ALTER TABLE "Vehicles"
                        ADD COLUMN "CurrentMileage" integer NOT NULL DEFAULT 0;

                    UPDATE "Vehicles" AS vehicle
                    SET "CurrentMileage" = latest_trip."EndMileage"
                    FROM (
                        SELECT DISTINCT ON ("VehicleId") "VehicleId", "EndMileage"
                        FROM "VehicleTripRecords"
                        ORDER BY "VehicleId", "EndedAt" DESC, "StartedAt" DESC
                    ) AS latest_trip
                    WHERE vehicle."Id" = latest_trip."VehicleId";

                    ALTER TABLE "Vehicles"
                        ALTER COLUMN "CurrentMileage" DROP DEFAULT;
                END IF;

                IF NOT EXISTS (
                    SELECT 1
                    FROM pg_constraint
                    WHERE conname = 'CK_Vehicles_CurrentMileage_NonNegative'
                        AND conrelid = '"Vehicles"'::regclass
                ) THEN
                    ALTER TABLE "Vehicles"
                        ADD CONSTRAINT "CK_Vehicles_CurrentMileage_NonNegative"
                        CHECK ("CurrentMileage" >= 0);
                END IF;
            END;
            $$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
