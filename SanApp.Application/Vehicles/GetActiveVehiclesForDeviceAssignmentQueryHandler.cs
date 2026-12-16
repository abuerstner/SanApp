using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetActiveVehiclesForDeviceAssignmentQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetActiveVehiclesForDeviceAssignmentQuery, OperationResult<IReadOnlyList<VehicleAssignmentOption>>>
{
    public async Task<OperationResult<IReadOnlyList<VehicleAssignmentOption>>> Handle(
        GetActiveVehiclesForDeviceAssignmentQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VehicleAssignmentOption>? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var matches = await vehicles.ListAsync(new ActiveVehiclesForDeviceAssignmentSpecification(), token)
                .ConfigureAwait(false);
            result = matches.Select(vehicle =>
                new VehicleAssignmentOption(vehicle.Id.Value, vehicle.LicensePlate, vehicle.RadioCallSign)).ToArray();
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<IReadOnlyList<VehicleAssignmentOption>>.Failure(new ResultError(
                    "MedicalDevices.ActiveVehiclesQueryFailed", "Die aktiven Fahrzeuge konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<IReadOnlyList<VehicleAssignmentOption>>.Success(result)
            : OperationResult<IReadOnlyList<VehicleAssignmentOption>>.Failure(operation.Errors.ToArray());
    }
}