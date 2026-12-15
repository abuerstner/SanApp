using SanApp.Application.MedicalDevices;

namespace SanApp.Infrastructure.MedicalDevices;

public sealed class BerlinMedicalDeviceClock(TimeProvider timeProvider) : IMedicalDeviceClock
{
    private static readonly TimeZoneInfo BerlinTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public DateOnly GetCurrentDate() => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), BerlinTimeZone).DateTime);
}