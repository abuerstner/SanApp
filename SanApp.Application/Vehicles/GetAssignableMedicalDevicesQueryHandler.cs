using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.Vehicles;

public sealed class GetAssignableMedicalDevicesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> medicalDevices,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetAssignableMedicalDevicesQuery, OperationResult<IReadOnlyList<MedicalDeviceResult>>>
{
    public async Task<OperationResult<IReadOnlyList<MedicalDeviceResult>>> Handle(
        GetAssignableMedicalDevicesQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<MedicalDeviceResult>? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            var devices = await medicalDevices.ListAsync(new AssignableMedicalDevicesForVehiclesSpecification(), token)
                .ConfigureAwait(false);
            result = devices.Select(MedicalDeviceResult.From).ToArray();
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<IReadOnlyList<MedicalDeviceResult>>.Failure(new ResultError(
                    "Vehicles.AssignableDevicesQueryFailed", "Die zuweisbaren Geräte konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<IReadOnlyList<MedicalDeviceResult>>.Success(result)
            : OperationResult<IReadOnlyList<MedicalDeviceResult>>.Failure(operation.Errors.ToArray());
    }
}