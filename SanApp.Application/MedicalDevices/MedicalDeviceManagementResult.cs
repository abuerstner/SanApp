using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record MedicalDeviceManagementResult(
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
    DateOnly NextInspectionDueDate)
{
    public Guid CategoryId { get; init; }

    public static MedicalDeviceManagementResult From(MedicalDevice device) => new(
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
        device.NextInspectionDueDate)
    {
        CategoryId = device.CategoryId.Value
    };
}