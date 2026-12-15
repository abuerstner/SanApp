using Moq;
using SanApp.Infrastructure.MedicalDevices;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class BerlinMedicalDeviceClockTests
{
    [Theory]
    [InlineData("2026-01-01T22:59:59Z", 2026, 1, 1)]
    [InlineData("2026-01-01T23:00:00Z", 2026, 1, 2)]
    [InlineData("2026-07-01T21:59:59Z", 2026, 7, 1)]
    [InlineData("2026-07-01T22:00:00Z", 2026, 7, 2)]
    public void Clock_uses_berlin_calendar_day_in_winter_and_summer(
        string utcValue, int year, int month, int day)
    {
        var timeProvider = new Mock<TimeProvider>();
        timeProvider.Setup(provider => provider.GetUtcNow()).Returns(DateTimeOffset.Parse(utcValue));
        var clock = new BerlinMedicalDeviceClock(timeProvider.Object);

        Assert.Equal(new DateOnly(year, month, day), clock.GetCurrentDate());
    }
}