using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.Common;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.MedicalDevices;

public sealed class CreateMedicalDeviceCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IRepository<Vehicle> vehicles,
    IRepository<MedicalDeviceCategory> categories,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceClock clock,
    IMedicalDeviceStatusSynchronizer statusSynchronizer,
    IMedicalDeviceInventoryNumberGenerator inventoryNumberGenerator)
    : ICommandHandler<CreateMedicalDeviceCommand, OperationResult<MedicalDeviceResult>>
{
    public async Task<OperationResult<MedicalDeviceResult>> Handle(
        CreateMedicalDeviceCommand command,
        CancellationToken cancellationToken)
    {
        MedicalDeviceResult? createdDevice = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (!ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType))
            {
                return InvalidDevice("Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
            }

            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            if (command.CategoryId == Guid.Empty)
            {
                return InvalidDevice("Wählen Sie eine aktive Gerätekategorie aus.");
            }

            var settings = await settingsRepository.FirstOrDefaultAsync(
                    new MedicalDeviceSettingsByIdSpecification(1), token)
                .ConfigureAwait(false);
            if (settings is null)
            {
                return SettingsUnavailable();
            }

            var category = await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByIdSpecification(new MedicalDeviceCategoryId(command.CategoryId)), token)
                .ConfigureAwait(false);
            if (category is null || !category.IsActive)
            {
                return InvalidDevice("Wählen Sie eine aktive Gerätekategorie aus.");
            }

            var locationLabel = command.LocationLabel;
            var locationReference = command.LocationReference;
            if (command.AssignmentType == DeviceAssignmentType.Vehicle)
            {
                if (!Guid.TryParse(command.LocationReference, out var assignedVehicleId) || assignedVehicleId == Guid.Empty)
                {
                    return InvalidDevice("Wählen Sie ein aktives Fahrzeug aus.");
                }

                var assignedVehicle = await vehicles.FirstOrDefaultAsync(
                    new VehicleByIdSpecification(new VehicleId(assignedVehicleId)), token).ConfigureAwait(false);
                if (assignedVehicle is null || assignedVehicle.IsDecommissioned)
                {
                    return InvalidDevice("Wählen Sie ein aktives Fahrzeug aus.");
                }

                locationLabel = $"{assignedVehicle.LicensePlate} – {assignedVehicle.RadioCallSign}";
                locationReference = assignedVehicle.Id.Value.ToString("D");
            }

            var generatedInventoryNumber = await inventoryNumberGenerator.GenerateNextAsync(token).ConfigureAwait(false);
            if (!InventoryNumber.TryCreate(generatedInventoryNumber, out var inventoryNumber) || inventoryNumber is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InventoryNumberGenerationFailed",
                    "Die Inventarnummer konnte nicht automatisch vergeben werden.",
                    ResultErrorType.Unavailable));
            }

            if (command.InspectionIntervalMonths <= 0
                || !DeviceLocationAssignment.TryCreate(
                    command.AssignmentType,
                    locationLabel,
                    locationReference,
                    out var assignment)
                || assignment is null
                || !MedicalDevice.TryCreate(
                    MedicalDeviceId.New(),
                    inventoryNumber,
                    command.SerialNumber,
                    command.Manufacturer,
                    command.Model,
                    category,
                    command.AcquisitionOrCommissioningDate,
                    assignment,
                    new InspectionInterval(command.InspectionIntervalMonths),
                    command.NextInspectionDueDate,
                    clock.GetCurrentDate(),
                    settings.WarningMonths,
                    out var device)
                || device is null)
            {
                return InvalidDevice("Die Gerätedaten sind ungültig.");
            }

            if (command.ImageData is not null && !device.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return InvalidDevice("Das Bild konnte nicht übernommen werden.");
            }

            await devices.AddAsync(device, token).ConfigureAwait(false);
            createdDevice = MedicalDeviceResult.From(device);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceResult>.Failure(operation.Errors.ToArray());
        }

        return createdDevice is null
            ? OperationResult<MedicalDeviceResult>.Failure(new ResultError(
                "MedicalDevices.CreationFailed", "Das Gerät konnte nicht erstellt werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceResult>.Success(createdDevice);
    }

    private static OperationResult InvalidDevice(string message) => OperationResult.Failure(new ResultError(
        "MedicalDevices.InvalidDevice", message, ResultErrorType.Validation));

    private static OperationResult SettingsUnavailable() => OperationResult.Failure(new ResultError(
        "MedicalDevices.SettingsUnavailable",
        "Die zentralen Geräteeinstellungen sind nicht verfügbar.",
        ResultErrorType.Unavailable));
}