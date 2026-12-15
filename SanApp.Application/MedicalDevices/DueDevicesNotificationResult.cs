using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record DueMedicalDeviceNotificationResult(
    Guid Id,
    DeviceStatus Status,
    DateOnly NextInspectionDueDate);

public sealed record DueDevicesNotificationResult(IReadOnlyList<DueMedicalDeviceNotificationResult> Devices)
{
    public int DueSoonCount => Devices.Count(device => device.Status == DeviceStatus.DueSoon);

    public int OverdueCount => Devices.Count(device => device.Status == DeviceStatus.Overdue);
}