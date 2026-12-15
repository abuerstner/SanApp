using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceForManagementQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetMedicalDeviceForManagementQuery, OperationResult<MedicalDeviceManagementResult>>
{
    public async Task<OperationResult<MedicalDeviceManagementResult>> Handle(
        GetMedicalDeviceForManagementQuery query,
        CancellationToken cancellationToken)
    {
        MedicalDeviceManagementResult? deviceResult = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, token)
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

            var device = await devices.FirstOrDefaultAsync(
                    new MedicalDeviceByIdSpecification(new MedicalDeviceId(query.Id)), token)
                .ConfigureAwait(false);
            if (device is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.NotFound", "Das Gerät wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (device.IsDecommissioned)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.Decommissioned",
                    "Ausgemusterte Geräte können nicht mehr geändert werden.",
                    ResultErrorType.Conflict));
            }

            deviceResult = MedicalDeviceManagementResult.From(device);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceManagementResult>.Failure(operation.Errors.ToArray());
        }

        return deviceResult is null
            ? OperationResult<MedicalDeviceManagementResult>.Failure(new ResultError(
                "MedicalDevices.ManagementQueryFailed",
                "Die Gerätedaten konnten nicht geladen werden.",
                ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceManagementResult>.Success(deviceResult);
    }
}