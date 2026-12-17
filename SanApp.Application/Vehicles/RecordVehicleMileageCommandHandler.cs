using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleMileageCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<RecordVehicleMileageCommand, OperationResult<VehicleMileageResult>>
{
    public async Task<OperationResult<VehicleMileageResult>> Handle(
        RecordVehicleMileageCommand command,
        CancellationToken cancellationToken)
    {
        VehicleMileageResult? result = null;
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
            if (!vehicle.TryRecordMileage(command.RecordedDate, command.Mileage, out var reading) || reading is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.MileageNotChronological",
                    vehicle.IsDecommissioned
                        ? "Für ausgemusterte Fahrzeuge kann kein Kilometerstand mehr erfasst werden."
                        : "Der Kilometerstand darf chronologisch nicht zurückgehen.",
                    vehicle.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleMileageResult.From(reading);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleMileageResult>.Failure(new ResultError(
                    "Vehicles.MileageRecordingFailed", "Der Kilometerstand konnte nicht gespeichert werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleMileageResult>.Success(result)
            : OperationResult<VehicleMileageResult>.Failure(operation.Errors.ToArray());
    }
}