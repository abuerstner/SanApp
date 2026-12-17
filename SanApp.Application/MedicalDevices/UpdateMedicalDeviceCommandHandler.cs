using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;
using SanApp.Application.Vehicles;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IRepository<Vehicle> vehicles,
    IRepository<MedicalDeviceCategory> categories,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceClock clock,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : ICommandHandler<UpdateMedicalDeviceCommand, OperationResult<MedicalDeviceResult>>
{
    public async Task<OperationResult<MedicalDeviceResult>> Handle(
        UpdateMedicalDeviceCommand command,
        CancellationToken cancellationToken)
    {
        MedicalDeviceResult? updatedDevice = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (!ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType)
                || command.RemoveImage && command.ImageData is not null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidImage",
                    "Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.",
                    ResultErrorType.Validation));
            }

            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            var deviceId = new MedicalDeviceId(command.Id);
            var device = await devices.FirstOrDefaultAsync(new MedicalDeviceByIdSpecification(deviceId), token)
                .ConfigureAwait(false);
            if (device is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.NotFound", "Das Gerät wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (command.CategoryId == Guid.Empty)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidCategory", "Wählen Sie eine aktive Gerätekategorie aus.", ResultErrorType.Validation));
            }


            var settings = await settingsRepository.FirstOrDefaultAsync(
                    new MedicalDeviceSettingsByIdSpecification(1), token)
                .ConfigureAwait(false);
            if (settings is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.SettingsUnavailable",
                    "Die zentralen Geräteeinstellungen sind nicht verfügbar.",
                    ResultErrorType.Unavailable));
            }

            var categoryId = new MedicalDeviceCategoryId(command.CategoryId);
            var category = await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByIdSpecification(categoryId), token)
                .ConfigureAwait(false);
            if (category is null || (!category.IsActive && categoryId != device.CategoryId))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidCategory", "Wählen Sie eine aktive Gerätekategorie aus.", ResultErrorType.Validation));
            }

            if (command.ImageData is not null && !ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidImage",
                    "Das Bild konnte nicht übernommen werden.",
                    ResultErrorType.Validation));
            }

            var locationLabel = command.LocationLabel;
            var locationReference = command.LocationReference;
            if (command.AssignmentType == DeviceAssignmentType.Vehicle)
            {
                if (!Guid.TryParse(command.LocationReference, out var assignedVehicleId) || assignedVehicleId == Guid.Empty)
                {
                    return OperationResult.Failure(new ResultError(
                        "MedicalDevices.InvalidVehicle", "Wählen Sie ein aktives Fahrzeug aus.", ResultErrorType.Validation));
                }

                var assignedVehicle = await vehicles.FirstOrDefaultAsync(
                    new VehicleByIdSpecification(new VehicleId(assignedVehicleId)), token).ConfigureAwait(false);
                if (assignedVehicle is null || assignedVehicle.IsDecommissioned)
                {
                    return OperationResult.Failure(new ResultError(
                        "MedicalDevices.InvalidVehicle", "Wählen Sie ein aktives Fahrzeug aus.", ResultErrorType.Validation));
                }

                locationLabel = $"{assignedVehicle.RadioCallSign} – {assignedVehicle.LicensePlate}";
                locationReference = assignedVehicle.Id.Value.ToString("D");
            }

            if (command.InspectionIntervalMonths <= 0
                || !DeviceLocationAssignment.TryCreate(
                    command.AssignmentType,
                    locationLabel,
                    locationReference,
                    out var assignment)
                || assignment is null
                || !device.UpdateDetails(
                    device.InventoryNumber,
                    command.SerialNumber,
                    command.Manufacturer,
                    command.Model,
                    category,
                    command.AcquisitionOrCommissioningDate,
                    assignment,
                    new InspectionInterval(command.InspectionIntervalMonths),
                    command.NextInspectionDueDate,
                    clock.GetCurrentDate(),
                    settings.WarningMonths))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.UpdateUnavailable",
                    device.IsDecommissioned
                        ? "Ausgemusterte Geräte können nicht mehr geändert werden."
                        : "Die Gerätedaten sind ungültig.",
                    device.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation));
            }

            if (command.RemoveImage)
            {
                device.RemoveImage();
            }
            else if (command.ImageData is not null && !device.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidImage",
                    "Das Bild konnte nicht übernommen werden.",
                    ResultErrorType.Validation));
            }

            updatedDevice = MedicalDeviceResult.From(device);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceResult>.Failure(operation.Errors.ToArray());
        }

        return updatedDevice is null
            ? OperationResult<MedicalDeviceResult>.Failure(new ResultError(
                "MedicalDevices.UpdateFailed", "Die Geräteänderung konnte nicht gespeichert werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceResult>.Success(updatedDevice);
    }
}