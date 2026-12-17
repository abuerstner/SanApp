using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class ActivateVehicleTypeCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ActivateVehicleTypeCommand, OperationResult<VehicleTypeResult>>
{
    public async Task<OperationResult<VehicleTypeResult>> Handle(
        ActivateVehicleTypeCommand command,
        CancellationToken cancellationToken)
    {
        VehicleTypeResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesConfigure, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            if (command.Id == Guid.Empty)
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.InvalidType", "Die Fahrzeugtyp-ID ist ungültig.", ResultErrorType.Validation);
            }

            var vehicleType = await vehicleTypes.FirstOrDefaultAsync(
                    new VehicleTypeByIdSpecification(new VehicleTypeId(command.Id)), token)
                .ConfigureAwait(false);
            if (vehicleType is null) return VehicleOperationErrors.TypeNotFound();
            if (!vehicleType.TryUpdate(vehicleType.Name, true))
            {
                return VehicleOperationErrors.Failure(
                    "Vehicles.TypeActivationFailed", "Der Fahrzeugtyp konnte nicht aktiviert werden.", ResultErrorType.Conflict);
            }

            result = VehicleTypeResult.From(vehicleType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return CreateVehicleTypeCommandHandler.ToResult(
            operation, result, "Vehicles.TypeActivationFailed", "Der Fahrzeugtyp konnte nicht aktiviert werden.");
    }
}