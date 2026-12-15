namespace SanApp.Infrastructure.Persistence;

public sealed class MedicalDeviceStatusSyncState
{
    private MedicalDeviceStatusSyncState()
    {
    }

    public int Id { get; private set; }

    public DateOnly? LastSynchronizedDate { get; private set; }

    public int? WarningMonths { get; private set; }

    public void MarkSynchronized(DateOnly currentDate, int warningMonths)
    {
        LastSynchronizedDate = currentDate;
        WarningMonths = warningMonths;
    }

    public static MedicalDeviceStatusSyncState CreateDefault() => new() { Id = 1 };
}