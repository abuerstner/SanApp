using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<UpdateVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        UpdateVehicleCommand command,
        CancellationToken cancellationToken)
    {
        VehicleResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (!ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType)
                || command.RemoveImage && command.ImageData is not null)
            {
                return VehicleOperationErrors.InvalidVehicle("Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
            }

            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            if (string.IsNullOrWhiteSpace(command.LicensePlate))
            {
                return VehicleOperationErrors.InvalidVehicle("Geben Sie ein gültiges Kennzeichen ein.");
            }

            if (command.Id == Guid.Empty)
            {
                return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            }

            var vehicleId = new VehicleId(command.Id);
            var vehicle = await vehicles.FirstOrDefaultAsync(new VehicleByIdSpecification(vehicleId, includeType: true), token)
                .ConfigureAwait(false);
            if (vehicle is null)
            {
                return VehicleOperationErrors.NotFound();
            }

            if (command.VehicleTypeId == Guid.Empty)
            {
                return VehicleOperationErrors.InvalidVehicle("Wählen Sie einen aktiven Fahrzeugtyp aus.");
            }

            var typeId = new VehicleTypeId(command.VehicleTypeId);
            var type = await vehicleTypes.FirstOrDefaultAsync(new VehicleTypeByIdSpecification(typeId), token)
                .ConfigureAwait(false);
            if (type is null || (!type.IsActive && typeId != vehicle.VehicleTypeId))
            {
                return VehicleOperationErrors.InvalidVehicle("Wählen Sie einen aktiven Fahrzeugtyp aus.");
            }

            var normalizedLicensePlate = Vehicle.NormalizeLicensePlate(command.LicensePlate);
            if (await vehicles.FirstOrDefaultAsync(
                    new VehicleByNormalizedLicensePlateSpecification(normalizedLicensePlate, vehicleId), token)
                .ConfigureAwait(false) is not null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.LicensePlateAlreadyExists", "Ein Fahrzeug mit diesem Kennzeichen ist bereits vorhanden.",
                    ResultErrorType.Conflict);
            }

            if (command.ImageData is not null && !ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            {
                return VehicleOperationErrors.InvalidVehicle("Das Bild konnte nicht übernommen werden.");
            }

            if (!vehicle.TryUpdateDetails(
                    command.LicensePlate,
                    command.RadioCallSign,
                    type,
                    command.Manufacturer,
                    command.Model,
                    command.YearOfManufactureOrRegistration,
                    command.CurrentMileage ?? vehicle.CurrentMileage,
                    command.NextTechnicalInspectionDueDate,
                    command.NextMaintenanceDueDate,
                    clock.GetCurrentDate()))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.UpdateUnavailable",
                    vehicle.IsDecommissioned ? "Ausgemusterte Fahrzeuge können nicht mehr geändert werden." : "Die Fahrzeugdaten sind ungültig.",
                    vehicle.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation);
            }

            if (command.RemoveImage)
            {
                vehicle.RemoveImage();
            }
            else if (command.ImageData is not null && !vehicle.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return VehicleOperationErrors.InvalidVehicle("Das Bild konnte nicht übernommen werden.");
            }

            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<VehicleResult>.Failure(operation.Errors.ToArray());
        }

        return result is null
            ? OperationResult<VehicleResult>.Failure(new ResultError(
                "Vehicles.UpdateFailed", "Die Fahrzeugänderung konnte nicht gespeichert werden.", ResultErrorType.Unavailable))
            : OperationResult<VehicleResult>.Success(result);
    }
}