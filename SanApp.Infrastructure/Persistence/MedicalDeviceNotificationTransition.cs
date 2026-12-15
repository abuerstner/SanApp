using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence;

public sealed class MedicalDeviceNotificationTransition
{
    private MedicalDeviceNotificationTransition()
    {
    }

    public MedicalDeviceNotificationTransition(
        Guid id,
        MedicalDeviceId deviceId,
        string inventoryNumber,
        DeviceStatus status,
        DateOnly nextInspectionDueDate,
        DateTimeOffset occurredAtUtc)
    {
        Id = id;
        DeviceId = deviceId;
        InventoryNumber = inventoryNumber;
        Status = status;
        NextInspectionDueDate = nextInspectionDueDate;
        OccurredAtUtc = occurredAtUtc;
        IsCurrent = true;
    }

    public Guid Id { get; private set; }

    public MedicalDeviceId DeviceId { get; private set; }

    public string InventoryNumber { get; private set; } = string.Empty;

    public DeviceStatus Status { get; private set; }

    public DateOnly NextInspectionDueDate { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    public bool IsCurrent { get; private set; }

    public void MarkNotCurrent() => IsCurrent = false;
}