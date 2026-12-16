using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class CreateVehicleTypeCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateVehicleTypeCommand, OperationResult<VehicleTypeResult>>
{
    public async Task<OperationResult<VehicleTypeResult>> Handle(
        CreateVehicleTypeCommand command,
        CancellationToken cancellationToken)
    {
        VehicleTypeResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesConfigure, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 100)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidType", "Geben Sie einen Fahrzeugtyp mit höchstens 100 Zeichen ein.", ResultErrorType.Validation);
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await vehicleTypes.FirstOrDefaultAsync(
                    new VehicleTypeByNormalizedNameSpecification(normalizedName), token).ConfigureAwait(false) is not null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.TypeAlreadyExists", "Ein Fahrzeugtyp mit diesem Namen ist bereits vorhanden.", ResultErrorType.Conflict);
            }

            if (!VehicleType.TryCreate(VehicleTypeId.New(), command.Name, out var vehicleType) || vehicleType is null)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidType", "Der Fahrzeugtyp ist ungültig.", ResultErrorType.Validation);
            }

            await vehicleTypes.AddAsync(vehicleType, token).ConfigureAwait(false);
            result = VehicleTypeResult.From(vehicleType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return ToResult(operation, result, "Vehicles.TypeCreationFailed", "Der Fahrzeugtyp konnte nicht erstellt werden.");
    }

    internal static OperationResult<VehicleTypeResult> ToResult(
        OperationResult operation,
        VehicleTypeResult? result,
        string errorCode,
        string errorMessage) => !operation.IsSuccess
        ? OperationResult<VehicleTypeResult>.Failure(operation.Errors.ToArray())
        : result is null
            ? OperationResult<VehicleTypeResult>.Failure(new ResultError(errorCode, errorMessage, ResultErrorType.Unavailable))
            : OperationResult<VehicleTypeResult>.Success(result);
}