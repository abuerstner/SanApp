using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class LockVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<LockVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(LockVehicleCommand command, CancellationToken cancellationToken)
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
            if (!vehicle.TryLock(command.Reason, clock.GetCurrentDate()))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.LockUnavailable",
                    vehicle.IsDecommissioned ? "Ausgemusterte Fahrzeuge können nicht gesperrt werden." : "Die Sperre konnte nicht gesetzt werden.",
                    vehicle.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return ToResult(operation, result, "Vehicles.LockFailed", "Das Fahrzeug konnte nicht gesperrt werden.");
    }

    internal static OperationResult<VehicleResult> ToResult(
        OperationResult operation,
        VehicleResult? result,
        string errorCode,
        string errorMessage) => !operation.IsSuccess
        ? OperationResult<VehicleResult>.Failure(operation.Errors.ToArray())
        : result is null
            ? OperationResult<VehicleResult>.Failure(new ResultError(errorCode, errorMessage, ResultErrorType.Unavailable))
            : OperationResult<VehicleResult>.Success(result);
}