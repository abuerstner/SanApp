using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public interface IVehicleStatusSynchronizer
{
    Task<OperationResult> SynchronizeAsync(CancellationToken cancellationToken = default);
}