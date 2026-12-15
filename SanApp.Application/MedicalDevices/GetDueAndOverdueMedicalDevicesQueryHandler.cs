using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetDueAndOverdueMedicalDevicesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetDueAndOverdueMedicalDevicesQuery, OperationResult<DueDevicesNotificationResult>>
{
    public async Task<OperationResult<DueDevicesNotificationResult>> Handle(
        GetDueAndOverdueMedicalDevicesQuery query,
        CancellationToken cancellationToken)
    {
        DueDevicesNotificationResult? dueDevices = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesNotifications, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            var matches = await devices.ListAsync(new DueOrOverdueMedicalDevicesSpecification(), token)
                .ConfigureAwait(false);
            dueDevices = new DueDevicesNotificationResult(matches.Select(device =>
                new DueMedicalDeviceNotificationResult(
                    device.Id.Value,
                    device.Status,
                    device.NextInspectionDueDate)).ToArray());
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<DueDevicesNotificationResult>.Failure(operation.Errors.ToArray());
        }

        return dueDevices is null
            ? OperationResult<DueDevicesNotificationResult>.Failure(new ResultError(
                "MedicalDevices.DueDevicesQueryFailed",
                "Die Fälligkeitshinweise konnten nicht geladen werden.",
                ResultErrorType.Unavailable))
            : OperationResult<DueDevicesNotificationResult>.Success(dueDevices);
    }
}