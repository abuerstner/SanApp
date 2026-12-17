using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleTypeCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateVehicleTypeCommand, OperationResult<VehicleTypeResult>>
{
    public async Task<OperationResult<VehicleTypeResult>> Handle(
        UpdateVehicleTypeCommand command,
        CancellationToken cancellationToken)
    {
        VehicleTypeResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesConfigure, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            if (command.Id == Guid.Empty)
            {
                return VehicleOperationErrors.Failure("Vehicles.InvalidType", "Die Fahrzeugtyp-ID ist ungültig.", ResultErrorType.Validation);
            }

            var typeId = new VehicleTypeId(command.Id);
            var vehicleType = await vehicleTypes.FirstOrDefaultAsync(new VehicleTypeByIdSpecification(typeId), token)
                .ConfigureAwait(false);
            if (vehicleType is null) return VehicleOperationErrors.TypeNotFound();
            if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 100)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidType", "Geben Sie einen Fahrzeugtyp mit höchstens 100 Zeichen ein.", ResultErrorType.Validation);
            }

            if (!ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidTypeImage",
                    "Das Defaultbild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.",
                    ResultErrorType.Validation);
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await vehicleTypes.FirstOrDefaultAsync(
                    new VehicleTypeByNormalizedNameSpecification(normalizedName, typeId), token).ConfigureAwait(false) is not null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.TypeAlreadyExists", "Ein Fahrzeugtyp mit diesem Namen ist bereits vorhanden.", ResultErrorType.Conflict);
            }

            if (!vehicleType.TryUpdate(command.Name, command.IsActive)
                || !vehicleType.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidType", "Der Fahrzeugtyp ist ungültig.", ResultErrorType.Validation);
            }

            result = VehicleTypeResult.From(vehicleType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return CreateVehicleTypeCommandHandler.ToResult(
            operation, result, "Vehicles.TypeUpdateFailed", "Der Fahrzeugtyp konnte nicht geändert werden.");
    }
}