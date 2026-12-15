using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public interface IMedicalDeviceStatusSynchronizer
{
    Task<OperationResult> SynchronizeAsync(CancellationToken cancellationToken = default);
}