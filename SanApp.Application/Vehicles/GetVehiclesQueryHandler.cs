using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehiclesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetVehiclesQuery, OperationResult<VehicleListResult>>
{
    public async Task<OperationResult<VehicleListResult>> Handle(GetVehiclesQuery query, CancellationToken cancellationToken)
    {
        VehicleListResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesView, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            var specification = new VehiclesFilterSpecification(
                query.SearchText,
                query.Status,
                query.VehicleTypeId,
                query.SortBy,
                query.Descending,
                query.PageNumber,
                query.PageSize);
            var count = await vehicles.CountAsync(specification, token).ConfigureAwait(false);
            var matches = await vehicles.ListAsync(specification, token).ConfigureAwait(false);
            result = new VehicleListResult(matches.Select(VehicleResult.From).ToArray(), count, query.PageNumber, query.PageSize);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleListResult>.Failure(new ResultError(
                    "Vehicles.ListQueryFailed", "Die Fahrzeugliste konnte nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleListResult>.Success(result)
            : OperationResult<VehicleListResult>.Failure(operation.Errors.ToArray());
    }
}