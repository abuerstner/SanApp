namespace SanApp.Application.MedicalDevices;

public interface IMedicalDeviceClock
{
    DateOnly GetCurrentDate();
}