using System.ComponentModel.DataAnnotations.Schema;
using SanApp.Domain.Common;

namespace SanApp.Domain.MedicalDevices;

public sealed class MedicalDevice : AggregateRoot
{
    private readonly List<DeviceInspection> _inspections = [];

    private MedicalDevice()
    {
    }

    private MedicalDevice(
        MedicalDeviceId id,
        InventoryNumber inventoryNumber,
        string serialNumber,
        string manufacturer,
        string model,
        MedicalDeviceCategory category,
        DateOnly acquisitionOrCommissioningDate,
        DeviceLocationAssignment locationOrAssignment,
        InspectionInterval inspectionInterval,
        DateOnly nextInspectionDueDate)
    {
        Id = id;
        InventoryNumber = inventoryNumber;
        NormalizedInventoryNumber = inventoryNumber.NormalizedValue;
        SerialNumber = serialNumber;
        Manufacturer = manufacturer;
        Model = model;
        Category = category;
        CategoryId = category.Id;
        NormalizedSerialNumber = serialNumber.ToUpperInvariant();
        NormalizedManufacturer = manufacturer.ToUpperInvariant();
        NormalizedModel = model.ToUpperInvariant();
        NormalizedLocationLabel = locationOrAssignment.Label.ToUpperInvariant();
        AcquisitionOrCommissioningDate = acquisitionOrCommissioningDate;
        LocationOrAssignment = locationOrAssignment;
        InspectionInterval = inspectionInterval;
        NextInspectionDueDate = nextInspectionDueDate;
    }

    public MedicalDeviceId Id { get; private set; }

    public InventoryNumber InventoryNumber { get; private set; } = null!;

    public string NormalizedInventoryNumber { get; private set; } = string.Empty;

    public string SerialNumber { get; private set; } = string.Empty;

    public string Manufacturer { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public MedicalDeviceCategory Category { get; private set; } = null!;

    public MedicalDeviceCategoryId CategoryId { get; private set; }

    public string NormalizedSerialNumber { get; private set; } = string.Empty;

    public string NormalizedManufacturer { get; private set; } = string.Empty;

    public string NormalizedModel { get; private set; } = string.Empty;

    public string NormalizedLocationLabel { get; private set; } = string.Empty;

    public DateOnly AcquisitionOrCommissioningDate { get; private set; }

    public DeviceLocationAssignment LocationOrAssignment { get; private set; } = null!;

    public InspectionInterval InspectionInterval { get; private set; }

    public DateOnly NextInspectionDueDate { get; private set; }

    public DeviceStatus Status { get; private set; }

    public bool IsManuallyLocked { get; private set; }

    public bool IsInspectionLocked { get; private set; }

    public bool IsDecommissioned { get; private set; }

    public byte[]? ImageData { get; private set; }

    public string? ImageContentType { get; private set; }

    public IReadOnlyCollection<DeviceInspection> Inspections => _inspections.OrderBy(inspection => inspection.Sequence).ToArray();

    [NotMapped]
    public bool IsOperational => Status is DeviceStatus.Operational or DeviceStatus.DueSoon;

    public static bool TryCreate(
        MedicalDeviceId id,
        InventoryNumber? inventoryNumber,
        string? serialNumber,
        string? manufacturer,
        string? model,
        MedicalDeviceCategory? category,
        DateOnly acquisitionOrCommissioningDate,
        DeviceLocationAssignment? locationOrAssignment,
        InspectionInterval inspectionInterval,
        DateOnly nextInspectionDueDate,
        DateOnly currentDate,
        int warningMonths,
        out MedicalDevice? medicalDevice)
    {
        medicalDevice = null;
        if (id.Value == Guid.Empty
            || inventoryNumber is null
            || string.IsNullOrWhiteSpace(serialNumber)
            || string.IsNullOrWhiteSpace(manufacturer)
            || string.IsNullOrWhiteSpace(model)
            || category is null
            || !category.IsActive
            || locationOrAssignment is null
            || inspectionInterval.Months <= 0
            || warningMonths < 0)
        {
            return false;
        }

        medicalDevice = new MedicalDevice(
            id,
            inventoryNumber,
            serialNumber.Trim(),
            manufacturer.Trim(),
            model.Trim(),
            category,
            acquisitionOrCommissioningDate,
            locationOrAssignment,
            inspectionInterval,
            nextInspectionDueDate);
        medicalDevice.RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool UpdateDetails(
        InventoryNumber? inventoryNumber,
        string? serialNumber,
        string? manufacturer,
        string? model,
        MedicalDeviceCategory? category,
        DateOnly acquisitionOrCommissioningDate,
        DeviceLocationAssignment? locationOrAssignment,
        InspectionInterval inspectionInterval,
        DateOnly nextInspectionDueDate,
        DateOnly currentDate,
        int warningMonths)
    {
        if (IsDecommissioned
            || inventoryNumber is null
            || string.IsNullOrWhiteSpace(serialNumber)
            || string.IsNullOrWhiteSpace(manufacturer)
            || string.IsNullOrWhiteSpace(model)
            || category is null
            || (!category.IsActive && category.Id != CategoryId)
            || locationOrAssignment is null
            || inspectionInterval.Months <= 0
            || warningMonths < 0)
        {
            return false;
        }

        InventoryNumber = inventoryNumber;
        NormalizedInventoryNumber = inventoryNumber.NormalizedValue;
        SerialNumber = serialNumber.Trim();
        Manufacturer = manufacturer.Trim();
        Model = model.Trim();
        Category = category;
        CategoryId = category.Id;
        NormalizedSerialNumber = SerialNumber.ToUpperInvariant();
        NormalizedManufacturer = Manufacturer.ToUpperInvariant();
        NormalizedModel = Model.ToUpperInvariant();
        NormalizedLocationLabel = locationOrAssignment.Label.ToUpperInvariant();
        AcquisitionOrCommissioningDate = acquisitionOrCommissioningDate;
        LocationOrAssignment = locationOrAssignment;
        InspectionInterval = inspectionInterval;
        NextInspectionDueDate = nextInspectionDueDate;
        RefreshStatusCache(currentDate, warningMonths);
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

    public bool TryUpdateLocationAssignment(
        DeviceLocationAssignment? locationOrAssignment,
        DateOnly currentDate,
        int warningMonths)
    {
        if (IsDecommissioned || locationOrAssignment is null || warningMonths < 0)
        {
            return false;
        }

        LocationOrAssignment = locationOrAssignment;
        NormalizedLocationLabel = locationOrAssignment.Label.ToUpperInvariant();
        RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool TryRecordInspection(
        DateOnly inspectionDate,
        string? inspectorOrOrganization,
        InspectionOutcome outcome,
        string? inspectionTypeAndNotes,
        DateOnly currentDate,
        int warningMonths,
        out DeviceInspection? inspection,
        out string? error)
    {
        inspection = null;
        error = null;
        if (IsDecommissioned)
        {
            error = "Ausgemusterte Geräte können nicht mehr geändert werden.";
            return false;
        }

        if (_inspections.Count > 0 && inspectionDate < _inspections.Max(item => item.InspectionDate))
        {
            error = "Das Prüfdatum darf nicht vor dem Datum der zuletzt erfassten Prüfung liegen.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(inspectorOrOrganization)
            || string.IsNullOrWhiteSpace(inspectionTypeAndNotes)
            || !Enum.IsDefined(outcome)
            || warningMonths < 0)
        {
            error = "Die Prüfungsangaben sind ungültig.";
            return false;
        }

        DateOnly nextInspectionDueDate;
        try
        {
            nextInspectionDueDate = InspectionInterval.CalculateNextDueDate(inspectionDate);
        }
        catch (ArgumentOutOfRangeException)
        {
            error = "Das nächste Prüfdatum liegt außerhalb des gültigen Datumsbereichs.";
            return false;
        }
        inspection = new DeviceInspection(
            Guid.NewGuid(),
            Id,
            _inspections.Count == 0 ? 1 : checked(_inspections.Max(item => item.Sequence) + 1),
            inspectionDate,
            inspectorOrOrganization.Trim(),
            outcome,
            inspectionTypeAndNotes.Trim(),
            nextInspectionDueDate);
        _inspections.Add(inspection);
        NextInspectionDueDate = nextInspectionDueDate;
        IsInspectionLocked = outcome == InspectionOutcome.Failed;
        RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool Lock(DateOnly currentDate, int warningMonths)
    {
        if (IsDecommissioned || IsManuallyLocked || warningMonths < 0)
        {
            return false;
        }

        IsManuallyLocked = true;
        RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool Unlock(DateOnly currentDate, int warningMonths)
    {
        if (IsDecommissioned || !IsManuallyLocked || warningMonths < 0)
        {
            return false;
        }

        IsManuallyLocked = false;
        RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool Decommission(DateOnly currentDate, int warningMonths)
    {
        if (IsDecommissioned || warningMonths < 0)
        {
            return false;
        }

        IsDecommissioned = true;
        RefreshStatusCache(currentDate, warningMonths);
        return true;
    }

    public bool RefreshStatusCache(DateOnly currentDate, int warningMonths)
    {
        if (warningMonths < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(warningMonths));
        }

        var updatedStatus = CalculateStatus(currentDate, warningMonths);
        if (Status == updatedStatus)
        {
            return false;
        }

        Status = updatedStatus;
        return true;
    }

    public DeviceStatus CalculateStatus(DateOnly currentDate, int warningMonths)
    {
        if (warningMonths < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(warningMonths));
        }

        if (IsDecommissioned)
        {
            return DeviceStatus.Decommissioned;
        }

        if (IsManuallyLocked || IsInspectionLocked)
        {
            return DeviceStatus.Defective;
        }

        if (currentDate >= NextInspectionDueDate)
        {
            return DeviceStatus.Overdue;
        }

        var monthsUntilMaximumDate = (DateOnly.MaxValue.Year - currentDate.Year) * 12
            + DateOnly.MaxValue.Month - currentDate.Month;
        var warningEnd = warningMonths > monthsUntilMaximumDate
            ? DateOnly.MaxValue
            : currentDate.AddMonths(warningMonths);
        if (NextInspectionDueDate <= warningEnd)
        {
            return DeviceStatus.DueSoon;
        }

        return DeviceStatus.Operational;
    }
}