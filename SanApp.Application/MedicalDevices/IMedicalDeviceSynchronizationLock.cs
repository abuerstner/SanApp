namespace SanApp.Application.MedicalDevices;

public interface IMedicalDeviceSynchronizationLock
{
    Task AcquireAsync(CancellationToken cancellationToken = default);
}