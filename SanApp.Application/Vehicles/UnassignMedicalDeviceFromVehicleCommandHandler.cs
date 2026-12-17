using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class UnassignMedicalDeviceFromVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<MedicalDevice> medicalDevices,
    IRepository<MedicalDeviceSettings> medicalDeviceSettings,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer vehicleStatusSynchronizer,
    IMedicalDeviceStatusSynchronizer medicalDeviceStatusSynchronizer,
    IVehicleClock clock)
    : ICommandHandler<UnassignMedicalDeviceFromVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        UnassignMedicalDeviceFromVehicleCommand command,
        CancellationToken cancellationToken)
    {
        VehicleResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var vehicleSync = await vehicleStatusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!vehicleSync.IsSuccess) return vehicleSync;
            var deviceSync = await medicalDeviceStatusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!deviceSync.IsSuccess) return deviceSync;
            if (command.VehicleId == Guid.Empty || command.MedicalDeviceId == Guid.Empty)
            {
                return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug- oder Geräte-ID ist ungültig.");
            }

            var vehicleId = new VehicleId(command.VehicleId);
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleByIdSpecification(vehicleId, includeType: true), token).ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            var device = await medicalDevices.FirstOrDefaultAsync(
                new MedicalDeviceByIdSpecification(new MedicalDeviceId(command.MedicalDeviceId)), token).ConfigureAwait(false);
            if (device is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.MedicalDeviceNotFound", "Das medizinische Gerät wurde nicht gefunden.", ResultErrorType.NotFound);
            }

            var assignment = device.LocationOrAssignment;
            if (assignment.Type != DeviceAssignmentType.Vehicle || assignment.Reference != vehicleId.Value.ToString("D"))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.DeviceNotAssigned", "Das Gerät ist diesem Fahrzeug nicht zugeordnet.", ResultErrorType.Conflict);
            }

            var settings = await medicalDeviceSettings.FirstOrDefaultAsync(
                new MedicalDeviceSettingsByIdSpecification(1), token).ConfigureAwait(false);
            if (settings is null)
            {
                return VehicleOperationErrors.SettingsUnavailable();
            }

            if (!DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Nicht zugewiesen", null, out var unassigned)
                || !device.TryUpdateLocationAssignment(unassigned, clock.GetCurrentDate(), settings.WarningMonths))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.DeviceUnassignmentUnavailable", "Die Gerätezuordnung konnte nicht entfernt werden.",
                    device.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return LockVehicleCommandHandler.ToResult(
            operation, result, "Vehicles.DeviceUnassignmentFailed", "Die Gerätezuordnung konnte nicht entfernt werden.");
    }
}