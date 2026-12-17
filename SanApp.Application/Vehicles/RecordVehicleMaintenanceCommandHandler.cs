using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleMaintenanceCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<RecordVehicleMaintenanceCommand, OperationResult<VehicleMaintenanceResult>>
{
    public async Task<OperationResult<VehicleMaintenanceResult>> Handle(
        RecordVehicleMaintenanceCommand command,
        CancellationToken cancellationToken)
    {
        VehicleMaintenanceResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesMaintain, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (command.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleByIdSpecification(new VehicleId(command.VehicleId), includeType: true), token).ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            if (!vehicle.TryRecordMaintenance(
                    command.Type,
                    command.PerformedDate,
                    command.Workshop,
                    command.MileageAtRecord,
                    command.OutcomeAndNotes,
                    command.NextDueDate,
                    clock.GetCurrentDate(),
                    out var record,
                    out var error)
                || record is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.MaintenanceRecordInvalid",
                    error ?? "Die Wartungs- oder Prüfdaten sind ungültig.",
                    vehicle.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleMaintenanceResult.From(record);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleMaintenanceResult>.Failure(new ResultError(
                    "Vehicles.MaintenanceRecordingFailed", "Der Wartungseintrag konnte nicht gespeichert werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleMaintenanceResult>.Success(result)
            : OperationResult<VehicleMaintenanceResult>.Failure(operation.Errors.ToArray());
    }
}