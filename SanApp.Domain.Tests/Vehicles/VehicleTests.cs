using SanApp.Domain.Vehicles;

namespace SanApp.Domain.Tests.Vehicles;

public sealed class VehicleTests
{
    private static readonly DateOnly CurrentDate = new(2026, 12, 15);

    [Fact]
    public void Status_prioritizes_decommissioning_manual_lock_inspection_and_maintenance()
    {
        var dueMaintenance = CreateVehicle(nextMaintenanceDueDate: CurrentDate);
        var dueInspection = CreateVehicle(
            nextTechnicalInspectionDueDate: CurrentDate,
            nextMaintenanceDueDate: CurrentDate.AddDays(-1));
        var manuallyLocked = CreateVehicle();
        var decommissioned = CreateVehicle(nextTechnicalInspectionDueDate: CurrentDate);

        Assert.Equal(VehicleStatus.ConditionallyOperational, dueMaintenance.Status);
        Assert.True(dueMaintenance.IsOperational);
        Assert.Equal(VehicleStatus.Locked, dueInspection.Status);
        Assert.True(manuallyLocked.TryLock("Werkstatttermin", CurrentDate));
        Assert.Equal(VehicleStatus.Locked, manuallyLocked.Status);
        Assert.True(decommissioned.TryLock("Werkstatttermin", CurrentDate));
        Assert.True(decommissioned.TryDecommission("Fahrzeug ersetzt", CurrentDate));

        Assert.Equal(VehicleStatus.Decommissioned, decommissioned.Status);
        Assert.False(decommissioned.IsOperational);
        Assert.False(decommissioned.TryUnlock(CurrentDate));
        Assert.Equal(VehicleStatus.Decommissioned, decommissioned.RefreshStatus(CurrentDate.AddYears(10)));
    }

    [Fact]
    public void Due_dates_are_inclusive_and_future_dates_remain_operational()
    {
        var dueTomorrow = CreateVehicle(nextTechnicalInspectionDueDate: CurrentDate.AddDays(1));
        var dueToday = CreateVehicle(nextTechnicalInspectionDueDate: CurrentDate);

        Assert.Equal(VehicleStatus.Operational, dueTomorrow.Status);
        Assert.Equal(VehicleStatus.Locked, dueToday.Status);
        Assert.Equal(VehicleStatus.Locked, dueTomorrow.RefreshStatus(CurrentDate.AddDays(1)));
    }

    [Fact]
    public void License_plate_is_trimmed_and_normalized_for_uniqueness()
    {
        var vehicle = CreateVehicle(licensePlate: " b- 1234 ");

        Assert.Equal("b- 1234", vehicle.LicensePlate);
        Assert.Equal("B-1234", vehicle.NormalizedLicensePlate);
    }

    [Fact]
    public void Trip_records_store_required_details_and_update_current_mileage()
    {
        var vehicle = CreateVehicle(currentMileage: 10_000);
        var startedAt = new DateTime(2026, 12, 15, 8, 30, 0);
        var endedAt = new DateTime(2026, 12, 15, 9, 15, 0);

        var recorded = vehicle.TryRecordTrip(startedAt, endedAt, 10_000, 10_025, "Max Mustermann", "Patiententransport", out var trip);

        Assert.True(recorded);
        Assert.NotNull(trip);
        Assert.Equal(startedAt, trip.StartedAt);
        Assert.Equal(endedAt, trip.EndedAt);
        Assert.Equal(10_000, trip.StartMileage);
        Assert.Equal(10_025, trip.EndMileage);
        Assert.Equal("Max Mustermann", trip.Driver);
        Assert.Equal("Patiententransport", trip.Reason);
        Assert.Equal(10_025, vehicle.CurrentMileage);
    }

    [Fact]
    public void Trip_records_require_a_start_mileage_at_least_the_current_vehicle_mileage()
    {
        var vehicle = CreateVehicle(currentMileage: 10_000);
        Assert.True(vehicle.TryRecordTrip(
            new DateTime(2026, 12, 15, 8, 0, 0),
            new DateTime(2026, 12, 15, 9, 0, 0),
            10_000,
            10_200,
            "Max Mustermann",
            "Patiententransport",
            out _));

        Assert.Equal(10_200, vehicle.CurrentMileage);
        Assert.False(vehicle.TryRecordTrip(
            new DateTime(2026, 12, 16, 8, 0, 0),
            new DateTime(2026, 12, 16, 9, 0, 0),
            9_999,
            10_201,
            "Max Mustermann",
            "Patiententransport",
            out var trip));

        Assert.Null(trip);
        Assert.Equal(10_200, vehicle.CurrentMileage);
        Assert.Single(vehicle.TripRecords);
    }

    [Fact]
    public void Vehicle_creation_stores_the_master_data_mileage_and_rejects_negative_values()
    {
        var vehicle = CreateVehicle(currentMileage: 12_345);

        Assert.Equal(12_345, vehicle.CurrentMileage);
        Assert.False(Vehicle.TryCreate(
            VehicleId.New(),
            "B-5678",
            "Rotkreuz Berlin 1/83-1",
            VehicleType.CreateDefaultTypes().First(),
            "Hersteller",
            "Modell",
            2020,
            -1,
            CurrentDate.AddYears(1),
            null,
            CurrentDate,
            out _));
    }

    [Fact]
    public void Vehicle_details_can_update_master_data_mileage_without_regressing_below_trip_records()
    {
        var type = VehicleType.CreateDefaultTypes().First();
        var vehicle = CreateVehicle(currentMileage: 12_345);

        Assert.True(vehicle.TryUpdateDetails(
            vehicle.LicensePlate,
            vehicle.RadioCallSign,
            type,
            vehicle.Manufacturer,
            vehicle.Model,
            vehicle.YearOfManufactureOrRegistration,
            13_000,
            CurrentDate.AddYears(1),
            null,
            CurrentDate));
        Assert.Equal(13_000, vehicle.CurrentMileage);
        Assert.True(vehicle.TryRecordTrip(
            CurrentDate.ToDateTime(new TimeOnly(8, 0)),
            CurrentDate.ToDateTime(new TimeOnly(9, 0)),
            13_000,
            13_100,
            "Max Mustermann",
            "Patiententransport",
            out _));

        Assert.False(vehicle.TryUpdateDetails(
            vehicle.LicensePlate,
            vehicle.RadioCallSign,
            type,
            vehicle.Manufacturer,
            vehicle.Model,
            vehicle.YearOfManufactureOrRegistration,
            13_050,
            CurrentDate.AddYears(1),
            null,
            CurrentDate));
        Assert.Equal(13_100, vehicle.CurrentMileage);
    }

    [Fact]
    public void Trip_records_reject_invalid_details_overlaps_and_mileage_regressions()
    {
        var vehicle = CreateVehicle();
        var startedAt = new DateTime(2026, 12, 15, 8, 30, 0);
        var endedAt = new DateTime(2026, 12, 15, 9, 15, 0);
        Assert.True(vehicle.TryRecordTrip(startedAt, endedAt, 0, 10_025, "Max Mustermann", "Patiententransport", out _));

        Assert.False(vehicle.TryRecordTrip(endedAt, startedAt, 0, 10_026, "Fahrerin", "Rückfahrt", out var trip));
        Assert.Null(trip);
        Assert.False(vehicle.TryRecordTrip(startedAt.AddMinutes(30), endedAt.AddMinutes(30), 0, 10_026, "Fahrerin", "Doppelte Fahrt", out trip));
        Assert.Null(trip);
        Assert.False(vehicle.TryRecordTrip(endedAt, endedAt.AddMinutes(30), 10_025, 10_024, "Fahrerin", "Fahrt", out trip));
        Assert.Null(trip);
        Assert.False(vehicle.TryRecordTrip(endedAt, endedAt.AddMinutes(30), 10_025, 10_025, "Fahrerin", "Fahrt", out trip));
        Assert.Null(trip);
        Assert.False(vehicle.TryRecordTrip(endedAt, endedAt.AddMinutes(30), 10_025, 10_026, " ", "Fahrt", out trip));
        Assert.Null(trip);

        Assert.Single(vehicle.TripRecords);
        Assert.Equal(10_025, vehicle.CurrentMileage);
    }

    [Fact]
    public void Trip_records_store_wall_clock_times_without_a_timezone_kind()
    {
        var vehicle = CreateVehicle();

        Assert.True(vehicle.TryRecordTrip(
            new DateTime(2026, 12, 15, 8, 30, 0, DateTimeKind.Local),
            new DateTime(2026, 12, 15, 9, 15, 0, DateTimeKind.Local),
            0,
            10_025,
            "Max Mustermann",
            "Patiententransport",
            out var trip));

        Assert.NotNull(trip);
        Assert.Equal(DateTimeKind.Unspecified, trip.StartedAt.Kind);
        Assert.Equal(DateTimeKind.Unspecified, trip.EndedAt.Kind);
    }

    [Fact]
    public void Maintenance_records_update_the_matching_due_date_without_changing_trip_mileage()
    {
        var vehicle = CreateVehicle(
            nextTechnicalInspectionDueDate: CurrentDate,
            nextMaintenanceDueDate: CurrentDate.AddDays(-1));

        var recorded = vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.TechnicalInspection,
            CurrentDate,
            "Prüfstelle Nord",
            "Bestanden",
            CurrentDate.AddYears(2),
            CurrentDate,
            out var record,
            out var error);

        Assert.True(recorded);
        Assert.Null(error);
        Assert.NotNull(record);
        Assert.Equal(CurrentDate.AddYears(2), vehicle.NextTechnicalInspectionDueDate);
        Assert.Equal(CurrentDate.AddDays(-1), vehicle.NextMaintenanceDueDate);
        Assert.Equal(0, vehicle.CurrentMileage);
        Assert.Equal(VehicleStatus.ConditionallyOperational, vehicle.Status);
    }

    [Fact]
    public void Older_maintenance_record_cannot_replace_the_latest_due_date()
    {
        var vehicle = CreateVehicle();
        var latestDueDate = CurrentDate.AddMonths(6);
        Assert.True(vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.Maintenance,
            CurrentDate,
            "Werkstatt",
            "Wartung abgeschlossen",
            latestDueDate,
            CurrentDate,
            out _,
            out _));

        var recorded = vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.Maintenance,
            CurrentDate.AddDays(-1),
            "Ältere Werkstatt",
            "Älterer Eintrag",
            CurrentDate.AddMonths(3),
            CurrentDate,
            out var olderRecord,
            out var error);

        Assert.False(recorded);
        Assert.Null(olderRecord);
        Assert.NotNull(error);
        Assert.Equal(latestDueDate, vehicle.NextMaintenanceDueDate);
        Assert.Single(vehicle.MaintenanceRecords);
    }

    [Fact]
    public void Default_types_and_warning_settings_are_stable_and_use_two_months()
    {
        var types = VehicleType.CreateDefaultTypes();
        var settings = VehicleSettings.CreateDefault();

        Assert.Equal(["RTW", "KTW", "NotfallKTW", "NEF", "Mannschaftstransportwagen"],
            types.Select(vehicleType => vehicleType.Name));
        var typeImagePaths = types.ToDictionary(vehicleType => vehicleType.Name, vehicleType => vehicleType.ImagePath);
        Assert.Equal("/pictures/RTW.jpeg", typeImagePaths["RTW"]);
        Assert.Equal("/pictures/NotfallRTW.jpeg", typeImagePaths["NotfallKTW"]);
        Assert.Equal(2, settings.WarningMonths);
        Assert.False(settings.Update(-1));
        Assert.Equal(2, settings.WarningMonths);
    }

    private static Vehicle CreateVehicle(
        string licensePlate = "B-1234",
        DateOnly? nextTechnicalInspectionDueDate = null,
        DateOnly? nextMaintenanceDueDate = null,
        int currentMileage = 0)
    {
        var type = VehicleType.CreateDefaultTypes().First();
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(),
            licensePlate,
            "Rotkreuz Berlin 1/83-1",
            type,
            "Hersteller",
            "Modell",
            2020,
            currentMileage,
            nextTechnicalInspectionDueDate ?? CurrentDate.AddYears(1),
            nextMaintenanceDueDate,
            CurrentDate,
            out var vehicle));
        return Assert.IsType<Vehicle>(vehicle);
    }
}