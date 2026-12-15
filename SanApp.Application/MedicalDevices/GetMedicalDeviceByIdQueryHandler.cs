using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceByIdQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetMedicalDeviceByIdQuery, OperationResult<MedicalDeviceResult>>
{
    public async Task<OperationResult<MedicalDeviceResult>> Handle(
        GetMedicalDeviceByIdQuery query,
        CancellationToken cancellationToken)
    {
        MedicalDeviceResult? deviceResult = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesView, token)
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
                    new MedicalDeviceByIdSpecification(new MedicalDeviceId(query.Id), true), token)
                .ConfigureAwait(false);
            if (device is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.NotFound", "Das Gerät wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            deviceResult = MedicalDeviceResult.From(device);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceResult>.Failure(operation.Errors.ToArray());
        }

        return deviceResult is null
            ? OperationResult<MedicalDeviceResult>.Failure(new ResultError(
                "MedicalDevices.QueryFailed", "Das Gerät konnte nicht geladen werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceResult>.Success(deviceResult);
    }
}