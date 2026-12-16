using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class DecommissionVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<SanApp.Domain.MedicalDevices.MedicalDevice> medicalDevices,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<DecommissionVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        DecommissionVehicleCommand command,
        CancellationToken cancellationToken)
    {
        VehicleResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (command.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicleId = new VehicleId(command.VehicleId);
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleByIdSpecification(vehicleId, includeType: true), token).ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            if (await medicalDevices.CountAsync(new MedicalDevicesByVehicleIdSpecification(vehicleId), token).ConfigureAwait(false) > 0)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.DevicesStillAssigned",
                    "Vor dem Ausmustern müssen alle zugeordneten Geräte auf einen anderen Standort umgehängt werden.",
                    ResultErrorType.Conflict);
            }

            if (!vehicle.TryDecommission(command.Reason, clock.GetCurrentDate()))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.DecommissionUnavailable",
                    vehicle.IsDecommissioned ? "Das Fahrzeug ist bereits ausgemustert." : "Die Ausmusterung konnte nicht durchgeführt werden.",
                    ResultErrorType.Conflict);
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return LockVehicleCommandHandler.ToResult(
            operation, result, "Vehicles.DecommissionFailed", "Das Fahrzeug konnte nicht ausgemustert werden.");
    }
}