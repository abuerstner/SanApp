using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleTripCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<RecordVehicleTripCommand, OperationResult<VehicleTripResult>>
{
    public async Task<OperationResult<VehicleTripResult>> Handle(
        RecordVehicleTripCommand command,
        CancellationToken cancellationToken)
    {
        VehicleTripResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (command.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleWithDetailsByIdSpecification(new VehicleId(command.VehicleId)), token).ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            if (!vehicle.TryRecordTrip(
                    command.StartedAt,
                    command.EndedAt,
                    command.StartMileage,
                    command.EndMileage,
                    command.Driver,
                    command.Reason,
                    out var record)
                || record is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.TripRecordInvalid",
                    vehicle.IsDecommissioned
                        ? "Für ausgemusterte Fahrzeuge kann keine Fahrt mehr erfasst werden."
                        : "Die Fahrt ist ungültig, überschneidet sich mit einer anderen Fahrt oder der Endkilometerstand ist nicht chronologisch.",
                    vehicle.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleTripResult.From(record);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleTripResult>.Failure(new ResultError(
                    "Vehicles.TripRecordingFailed", "Die Fahrt konnte nicht gespeichert werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleTripResult>.Success(result)
            : OperationResult<VehicleTripResult>.Failure(operation.Errors.ToArray());
    }
}