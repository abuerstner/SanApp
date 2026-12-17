using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class CreateVehicleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : ICommandHandler<CreateVehicleCommand, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        CreateVehicleCommand command,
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

            if (!ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType))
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

            var type = command.VehicleTypeId == Guid.Empty
                ? null
                : await vehicleTypes.FirstOrDefaultAsync(
                    new VehicleTypeByIdSpecification(new VehicleTypeId(command.VehicleTypeId)), token).ConfigureAwait(false);
            if (type is null || !type.IsActive)
            {
                return VehicleOperationErrors.InvalidVehicle("Wählen Sie einen aktiven Fahrzeugtyp aus.");
            }

            var normalizedLicensePlate = Vehicle.NormalizeLicensePlate(command.LicensePlate);
            if (await vehicles.FirstOrDefaultAsync(
                    new VehicleByNormalizedLicensePlateSpecification(normalizedLicensePlate), token)
                .ConfigureAwait(false) is not null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.LicensePlateAlreadyExists", "Ein Fahrzeug mit diesem Kennzeichen ist bereits vorhanden.",
                    ResultErrorType.Conflict);
            }

            var currentDate = clock.GetCurrentDate();
            if (!Vehicle.TryCreate(
                    VehicleId.New(),
                    command.LicensePlate,
                    command.RadioCallSign,
                    type,
                    command.Manufacturer,
                    command.Model,
                    command.YearOfManufactureOrRegistration,
                    command.CurrentMileage,
                    command.NextTechnicalInspectionDueDate,
                    command.NextMaintenanceDueDate,
                    currentDate,
                    out var vehicle)
                || vehicle is null)
            {
                return VehicleOperationErrors.InvalidVehicle();
            }

            if (command.ImageData is not null && !vehicle.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return VehicleOperationErrors.InvalidVehicle("Das Bild konnte nicht übernommen werden.");
            }

            await vehicles.AddAsync(vehicle, token).ConfigureAwait(false);
            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<VehicleResult>.Failure(operation.Errors.ToArray());
        }

        return result is null
            ? OperationResult<VehicleResult>.Failure(new ResultError(
                "Vehicles.CreationFailed", "Das Fahrzeug konnte nicht erstellt werden.", ResultErrorType.Unavailable))
            : OperationResult<VehicleResult>.Success(result);
    }
}