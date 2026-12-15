namespace SanApp.Application.MedicalDevices;

public interface IMedicalDeviceInventoryNumberGenerator
{
    Task<string> GenerateNextAsync(CancellationToken cancellationToken = default);
}