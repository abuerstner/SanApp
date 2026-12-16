using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleTypesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetVehicleTypesQuery, OperationResult<IReadOnlyList<VehicleTypeResult>>>
{
    public async Task<OperationResult<IReadOnlyList<VehicleTypeResult>>> Handle(
        GetVehicleTypesQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VehicleTypeResult>? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var requiredPermission = query.IncludeInactive
                ? PermissionCatalog.VehiclesConfigure
                : PermissionCatalog.VehiclesView;
            var permission = await authorization.EnsurePermissionAsync(requiredPermission, token).ConfigureAwait(false);
            if (!permission.IsSuccess && !query.IncludeInactive)
            {
                permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token)
                    .ConfigureAwait(false);
            }

            if (!permission.IsSuccess) return permission;
            var matches = await vehicleTypes.ListAsync(new VehicleTypesSpecification(query.IncludeInactive), token)
                .ConfigureAwait(false);
            result = matches.Select(VehicleTypeResult.From).ToArray();
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<IReadOnlyList<VehicleTypeResult>>.Failure(new ResultError(
                    "Vehicles.TypesQueryFailed", "Die Fahrzeugtypen konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<IReadOnlyList<VehicleTypeResult>>.Success(result)
            : OperationResult<IReadOnlyList<VehicleTypeResult>>.Failure(operation.Errors.ToArray());
    }
}