using SanApp.Application.Vehicles;

namespace SanApp.Infrastructure.Vehicles;

public sealed class BerlinVehicleClock(TimeProvider timeProvider) : IVehicleClock
{
    private static readonly TimeZoneInfo BerlinTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public DateOnly GetCurrentDate() => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), BerlinTimeZone).DateTime);
}