using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class AssignMedicalDeviceToVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<MedicalDevice> medicalDevices,
    IRepository<MedicalDeviceSettings> medicalDeviceSettings,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer vehicleStatusSynchronizer,
    IMedicalDeviceStatusSynchronizer medicalDeviceStatusSynchronizer,
    IVehicleClock clock)
    : ICommandHandler<AssignMedicalDeviceToVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        AssignMedicalDeviceToVehicleCommand command,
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
            if (vehicle.IsDecommissioned)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.VehicleInactive", "Ausgemusterte Fahrzeuge können keine Geräte aufnehmen.", ResultErrorType.Conflict);
            }

            var device = await medicalDevices.FirstOrDefaultAsync(
                new MedicalDeviceByIdSpecification(new MedicalDeviceId(command.MedicalDeviceId)), token).ConfigureAwait(false);
            if (device is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.MedicalDeviceNotFound", "Das medizinische Gerät wurde nicht gefunden.", ResultErrorType.NotFound);
            }

            var settings = await medicalDeviceSettings.FirstOrDefaultAsync(
                new MedicalDeviceSettingsByIdSpecification(1), token).ConfigureAwait(false);
            if (settings is null)
            {
                return VehicleOperationErrors.SettingsUnavailable();
            }

            var label = $"{vehicle.RadioCallSign} – {vehicle.LicensePlate}";
            if (!DeviceLocationAssignment.TryCreate(DeviceAssignmentType.Vehicle, label, vehicleId.Value.ToString("D"), out var assignment)
                || !device.TryUpdateLocationAssignment(assignment, clock.GetCurrentDate(), settings.WarningMonths))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.DeviceAssignmentUnavailable",
                    device.IsDecommissioned ? "Ausgemusterte Geräte können nicht zugewiesen werden." : "Das Gerät konnte nicht zugewiesen werden.",
                    device.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return LockVehicleCommandHandler.ToResult(
            operation, result, "Vehicles.DeviceAssignmentFailed", "Das Gerät konnte nicht zugewiesen werden.");
    }
}