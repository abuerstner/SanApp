using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class UnlockVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<UnlockVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(UnlockVehicleCommand command, CancellationToken cancellationToken)
    {
        VehicleResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (command.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleByIdSpecification(new VehicleId(command.VehicleId), includeType: true), token).ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            if (!vehicle.TryUnlock(clock.GetCurrentDate()))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.UnlockUnavailable", "Die manuelle Fahrzeugsperre kann nicht aufgehoben werden.", ResultErrorType.Conflict);
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return LockVehicleCommandHandler.ToResult(operation, result, "Vehicles.UnlockFailed", "Die Sperre konnte nicht aufgehoben werden.");
    }
}