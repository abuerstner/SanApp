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
    public void Mileage_history_rejects_chronological_regressions_and_updates_current_mileage()
    {
        var vehicle = CreateVehicle(currentMileage: 10_000);

        Assert.False(vehicle.TryRecordMileage(CurrentDate.AddDays(1), 9_999, out var rejected));
        Assert.Null(rejected);
        Assert.False(vehicle.TryRecordMileage(CurrentDate.AddDays(-1), 10_001, out rejected));
        Assert.Null(rejected);
        Assert.True(vehicle.TryRecordMileage(CurrentDate.AddDays(1), 10_500, out var accepted));

        Assert.NotNull(accepted);
        Assert.Equal(10_500, vehicle.CurrentMileage);
        Assert.Equal(2, vehicle.MileageReadings.Count);
    }

    [Fact]
    public void Maintenance_records_update_the_matching_due_date_and_mileage()
    {
        var vehicle = CreateVehicle(
            nextTechnicalInspectionDueDate: CurrentDate,
            nextMaintenanceDueDate: CurrentDate.AddDays(-1));

        var recorded = vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.TechnicalInspection,
            CurrentDate,
            "Prüfstelle Nord",
            10_200,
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
        Assert.Equal(10_200, vehicle.CurrentMileage);
        Assert.Equal(VehicleStatus.ConditionallyOperational, vehicle.Status);
    }

    [Fact]
    public void Maintenance_record_with_rollback_mileage_is_rejected_without_mutation()
    {
        var vehicle = CreateVehicle(currentMileage: 10_000);

        var recorded = vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.Maintenance,
            CurrentDate.AddDays(1),
            "Werkstatt",
            9_999,
            "Wartung abgeschlossen",
            CurrentDate.AddYears(1),
            CurrentDate,
            out var record,
            out var error);

        Assert.False(recorded);
        Assert.Null(record);
        Assert.NotNull(error);
        Assert.Empty(vehicle.MaintenanceRecords);
        Assert.Equal(10_000, vehicle.CurrentMileage);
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
            10_000,
            "Wartung abgeschlossen",
            latestDueDate,
            CurrentDate,
            out _,
            out _));

        var recorded = vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.Maintenance,
            CurrentDate.AddDays(-1),
            "Ältere Werkstatt",
            10_000,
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
        int currentMileage = 10_000,
        DateOnly? nextTechnicalInspectionDueDate = null,
        DateOnly? nextMaintenanceDueDate = null)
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