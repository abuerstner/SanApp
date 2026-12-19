using System.ComponentModel.DataAnnotations.Schema;
using SanApp.Domain.Common;

namespace SanApp.Domain.Vehicles;

public sealed class Vehicle : AggregateRoot
{
    private readonly List<VehicleMaintenanceRecord> _maintenanceRecords = [];
    private readonly List<VehicleMileageEntry> _mileageReadings = [];
    private readonly List<VehicleTripRecord> _tripRecords = [];

    private Vehicle()
    {
    }

    private Vehicle(
        VehicleId id,
        string licensePlate,
        string radioCallSign,
        VehicleType vehicleType,
        string manufacturer,
        string model,
        int yearOfManufactureOrRegistration,
        int currentMileage,
        DateOnly nextTechnicalInspectionDueDate,
        DateOnly? nextMaintenanceDueDate,
        DateOnly currentDate)
    {
        Id = id;
        LicensePlate = licensePlate.Trim();
        NormalizedLicensePlate = NormalizeLicensePlate(LicensePlate);
        RadioCallSign = radioCallSign.Trim();
        VehicleType = vehicleType;
        VehicleTypeId = vehicleType.Id;
        Manufacturer = manufacturer.Trim();
        Model = model.Trim();
        YearOfManufactureOrRegistration = yearOfManufactureOrRegistration;
        CurrentMileage = currentMileage;
        NextTechnicalInspectionDueDate = nextTechnicalInspectionDueDate;
        NextMaintenanceDueDate = nextMaintenanceDueDate;
        _mileageReadings.Add(new VehicleMileageEntry(Guid.NewGuid(), id, currentDate, currentMileage));
        RefreshStatus(currentDate);
    }

    public VehicleId Id { get; private set; }

    public string LicensePlate { get; private set; } = string.Empty;

    public string NormalizedLicensePlate { get; private set; } = string.Empty;

    public string RadioCallSign { get; private set; } = string.Empty;

    public VehicleTypeId VehicleTypeId { get; private set; }

    public VehicleType VehicleType { get; private set; } = null!;

    public string Manufacturer { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public int YearOfManufactureOrRegistration { get; private set; }

    public int CurrentMileage { get; private set; }

    public DateOnly NextTechnicalInspectionDueDate { get; private set; }

    public DateOnly? NextMaintenanceDueDate { get; private set; }

    public VehicleStatus Status { get; private set; }

    public bool IsManuallyLocked { get; private set; }

    public string? ManualLockReason { get; private set; }

    public bool IsDecommissioned { get; private set; }

    public string? DecommissionReason { get; private set; }

    public byte[]? ImageData { get; private set; }

    public string? ImageContentType { get; private set; }

    public IReadOnlyCollection<VehicleMaintenanceRecord> MaintenanceRecords =>
        _maintenanceRecords.OrderBy(record => record.PerformedDate).ThenBy(record => record.Id).ToArray();

    public IReadOnlyCollection<VehicleMileageEntry> MileageReadings =>
        _mileageReadings.OrderBy(reading => reading.RecordedDate).ThenBy(reading => reading.Id).ToArray();

    public IReadOnlyCollection<VehicleTripRecord> TripRecords =>
        _tripRecords.OrderBy(record => record.StartedAt).ThenBy(record => record.Id).ToArray();

    [NotMapped]
    public bool IsOperational => Status is VehicleStatus.Operational or VehicleStatus.ConditionallyOperational;

    public static bool TryCreate(
        VehicleId id,
        string? licensePlate,
        string? radioCallSign,
        VehicleType? vehicleType,
        string? manufacturer,
        string? model,
        int yearOfManufactureOrRegistration,
        int currentMileage,
        DateOnly nextTechnicalInspectionDueDate,
        DateOnly? nextMaintenanceDueDate,
        DateOnly currentDate,
        out Vehicle? vehicle)
    {
        vehicle = null;
        if (id.Value == Guid.Empty
            || !IsValidText(licensePlate, 30)
            || !IsValidText(radioCallSign, 100)
            || vehicleType is null
            || !vehicleType.IsActive
            || !IsValidText(manufacturer, 150)
            || !IsValidText(model, 150)
            || !IsValidYear(yearOfManufactureOrRegistration, currentDate)
            || currentMileage < 0)
        {
            return false;
        }

        vehicle = new Vehicle(
            id,
            licensePlate!,
            radioCallSign!,
            vehicleType,
            manufacturer!,
            model!,
            yearOfManufactureOrRegistration,
            currentMileage,
            nextTechnicalInspectionDueDate,
            nextMaintenanceDueDate,
            currentDate);
        return true;
    }

    public bool TryUpdateDetails(
        string? licensePlate,
        string? radioCallSign,
        VehicleType? vehicleType,
        string? manufacturer,
        string? model,
        int yearOfManufactureOrRegistration,
        DateOnly nextTechnicalInspectionDueDate,
        DateOnly? nextMaintenanceDueDate,
        DateOnly currentDate)
    {
        if (IsDecommissioned
            || !IsValidText(licensePlate, 30)
            || !IsValidText(radioCallSign, 100)
            || vehicleType is null
            || (!vehicleType.IsActive && vehicleType.Id != VehicleTypeId)
            || !IsValidText(manufacturer, 150)
            || !IsValidText(model, 150)
            || !IsValidYear(yearOfManufactureOrRegistration, currentDate))
        {
            return false;
        }

        LicensePlate = licensePlate!.Trim();
        NormalizedLicensePlate = NormalizeLicensePlate(LicensePlate);
        RadioCallSign = radioCallSign!.Trim();
        VehicleType = vehicleType;
        VehicleTypeId = vehicleType.Id;
        Manufacturer = manufacturer!.Trim();
        Model = model!.Trim();
        YearOfManufactureOrRegistration = yearOfManufactureOrRegistration;
        NextTechnicalInspectionDueDate = nextTechnicalInspectionDueDate;
        NextMaintenanceDueDate = nextMaintenanceDueDate;
        RefreshStatus(currentDate);
        return true;
    }

    public bool TrySetImage(byte[]? imageData, string? contentType)
    {
        if (!ImageUpload.IsValid(imageData, contentType))
        {
            return false;
        }

        ImageData = imageData!.ToArray();
        ImageContentType = contentType!.ToLowerInvariant();
        return true;
    }

    public void RemoveImage()
    {
        ImageData = null;
        ImageContentType = null;
    }

    public bool TryLock(string? reason, DateOnly currentDate)
    {
        if (IsDecommissioned || !IsValidText(reason, 500))
        {
            return false;
        }

        IsManuallyLocked = true;
        ManualLockReason = reason!.Trim();
        RefreshStatus(currentDate);
        return true;
    }

    public bool TryUnlock(DateOnly currentDate)
    {
        if (IsDecommissioned || !IsManuallyLocked)
        {
            return false;
        }

        IsManuallyLocked = false;
        ManualLockReason = null;
        RefreshStatus(currentDate);
        return true;
    }

    public bool TryDecommission(string? reason, DateOnly currentDate)
    {
        if (IsDecommissioned || !IsValidText(reason, 500))
        {
            return false;
        }

        IsDecommissioned = true;
        DecommissionReason = reason!.Trim();
        RefreshStatus(currentDate);
        return true;
    }

    public VehicleStatus RefreshStatus(DateOnly currentDate)
    {
        Status = IsDecommissioned
            ? VehicleStatus.Decommissioned
            : IsManuallyLocked || NextTechnicalInspectionDueDate <= currentDate
                ? VehicleStatus.Locked
                : NextMaintenanceDueDate is { } maintenanceDueDate && maintenanceDueDate <= currentDate
                    ? VehicleStatus.ConditionallyOperational
                    : VehicleStatus.Operational;
        return Status;
    }

    public bool TryRecordMileage(DateOnly recordedDate, int mileage, out VehicleMileageEntry? entry)
    {
        entry = null;
        if (IsDecommissioned || !IsMileageChronological(recordedDate, mileage))
        {
            return false;
        }

        entry = new VehicleMileageEntry(Guid.NewGuid(), Id, recordedDate, mileage);
        _mileageReadings.Add(entry);
        UpdateCurrentMileage();
        return true;
    }

    public bool TryRecordTrip(
        DateTime startedAt,
        DateTime endedAt,
        int endMileage,
        string? driver,
        string? reason,
        out VehicleTripRecord? record)
    {
        record = null;
        if (IsDecommissioned
            || endedAt <= startedAt
            || !IsValidText(driver, 200)
            || !IsValidText(reason, 1000)
            || _tripRecords.Any(existing => startedAt < existing.EndedAt && endedAt > existing.StartedAt))
        {
            return false;
        }

        var endedDate = DateOnly.FromDateTime(endedAt);
        if (!IsMileageChronological(endedDate, endMileage))
        {
            return false;
        }

        record = new VehicleTripRecord(
            Guid.NewGuid(),
            Id,
            DateTime.SpecifyKind(startedAt, DateTimeKind.Unspecified),
            DateTime.SpecifyKind(endedAt, DateTimeKind.Unspecified),
            endMileage,
            driver!.Trim(),
            reason!.Trim());
        _tripRecords.Add(record);
        _mileageReadings.Add(new VehicleMileageEntry(Guid.NewGuid(), Id, endedDate, endMileage));
        UpdateCurrentMileage();
        return true;
    }

    public bool TryRecordMaintenance(
        VehicleMaintenanceType type,
        DateOnly performedDate,
        string? workshop,
        int mileageAtRecord,
        string? outcomeAndNotes,
        DateOnly? nextDueDate,
        DateOnly currentDate,
        out VehicleMaintenanceRecord? record,
        out string? error)
    {
        record = null;
        error = null;
        if (IsDecommissioned
            || !Enum.IsDefined(type)
            || performedDate > currentDate
            || (type != VehicleMaintenanceType.Repair
                && _maintenanceRecords.Any(record => record.Type == type && record.PerformedDate > performedDate))
            || !IsValidText(workshop, 200)
            || !IsValidText(outcomeAndNotes, 2000)
            || (type == VehicleMaintenanceType.Repair && nextDueDate is not null)
            || (type != VehicleMaintenanceType.Repair
                && (nextDueDate is null || nextDueDate <= performedDate))
            || !IsMileageChronological(performedDate, mileageAtRecord))
        {
            error = "Die Wartungs- oder Prüfdaten sind ungültig oder der Kilometerstand ist chronologisch rückläufig.";
            return false;
        }

        record = new VehicleMaintenanceRecord(
            Guid.NewGuid(), Id, type, performedDate, workshop!.Trim(), mileageAtRecord, outcomeAndNotes!.Trim(), nextDueDate);
        _maintenanceRecords.Add(record);
        _mileageReadings.Add(new VehicleMileageEntry(Guid.NewGuid(), Id, performedDate, mileageAtRecord));
        UpdateCurrentMileage();

        if (type == VehicleMaintenanceType.TechnicalInspection)
        {
            NextTechnicalInspectionDueDate = nextDueDate!.Value;
        }
        else if (type == VehicleMaintenanceType.Maintenance)
        {
            NextMaintenanceDueDate = nextDueDate;
        }

        RefreshStatus(currentDate);
        return true;
    }

    private bool IsMileageChronological(DateOnly recordedDate, int mileage)
    {
        if (mileage < 0)
        {
            return false;
        }

        var previousReadings = _mileageReadings
            .Where(reading => reading.RecordedDate <= recordedDate)
            .Select(reading => reading.Mileage);
        var nextReadings = _mileageReadings
            .Where(reading => reading.RecordedDate > recordedDate)
            .Select(reading => reading.Mileage);
        return (!previousReadings.Any() || mileage >= previousReadings.Max())
            && (!nextReadings.Any() || mileage <= nextReadings.Min());
    }

    private void UpdateCurrentMileage()
    {
        var latestDate = _mileageReadings.Max(reading => reading.RecordedDate);
        CurrentMileage = _mileageReadings
            .Where(reading => reading.RecordedDate == latestDate)
            .Max(reading => reading.Mileage);
    }

    private static bool IsValidText(string? value, int maximumLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maximumLength;

    private static bool IsValidYear(int year, DateOnly currentDate) =>
        year >= 1886 && (year <= currentDate.Year || currentDate.Year < 9999 && year == currentDate.Year + 1);

    public static string NormalizeLicensePlate(string licensePlate) =>
        new(licensePlate.Where(character => !char.IsWhiteSpace(character)).Select(char.ToUpperInvariant).ToArray());
}