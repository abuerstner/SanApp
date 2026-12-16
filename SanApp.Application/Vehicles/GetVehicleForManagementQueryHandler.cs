using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleForManagementQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetVehicleForManagementQuery, OperationResult<VehicleResult>>
{
    public async Task<OperationResult<VehicleResult>> Handle(
        GetVehicleForManagementQuery query,
        CancellationToken cancellationToken)
    {
        VehicleResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (query.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicle = await vehicles.FirstOrDefaultAsync(
                new VehicleByIdSpecification(new VehicleId(query.VehicleId), includeType: true), token)
                .ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            result = VehicleResult.From(vehicle);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleResult>.Failure(new ResultError(
                    "Vehicles.ManagementQueryFailed", "Die Fahrzeugdaten konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleResult>.Success(result)
            : OperationResult<VehicleResult>.Failure(operation.Errors.ToArray());
    }
}