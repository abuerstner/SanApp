using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record MedicalDeviceResult(
    Guid Id,
    string InventoryNumber,
    string SerialNumber,
    string Manufacturer,
    string Model,
    string Category,
    DateOnly AcquisitionOrCommissioningDate,
    DeviceAssignmentType AssignmentType,
    string LocationLabel,
    string? LocationReference,
    int InspectionIntervalMonths,
    DateOnly NextInspectionDueDate,
    DeviceStatus Status,
    bool IsOperational,
    bool IsManuallyLocked,
    bool IsInspectionLocked,
    bool IsDecommissioned,
    IReadOnlyList<DeviceInspectionResult> Inspections)
{
    public static MedicalDeviceResult From(MedicalDevice device) => new(
        device.Id.Value,
        device.InventoryNumber.Value,
        device.SerialNumber,
        device.Manufacturer,
        device.Model,
        device.Category.Name,
        device.AcquisitionOrCommissioningDate,
        device.LocationOrAssignment.Type,
        device.LocationOrAssignment.Label,
        device.LocationOrAssignment.Reference,
        device.InspectionInterval.Months,
        device.NextInspectionDueDate,
        device.Status,
        device.IsOperational,
        device.IsManuallyLocked,
        device.IsInspectionLocked,
        device.IsDecommissioned,
        device.Inspections.Select(DeviceInspectionResult.From).ToArray());
}