using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceCreationDefaultsQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetMedicalDeviceCreationDefaultsQuery, OperationResult<MedicalDeviceCreationDefaultsResult>>
{
    public async Task<OperationResult<MedicalDeviceCreationDefaultsResult>> Handle(
        GetMedicalDeviceCreationDefaultsQuery query,
        CancellationToken cancellationToken)
    {
        MedicalDeviceCreationDefaultsResult? defaults = null;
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

            var settings = await settingsRepository.FirstOrDefaultAsync(
                    new MedicalDeviceSettingsByIdSpecification(1), token)
                .ConfigureAwait(false);
            if (settings is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.SettingsUnavailable",
                    "Die zentralen Geräteeinstellungen sind nicht verfügbar.",
                    ResultErrorType.Unavailable));
            }

            defaults = new MedicalDeviceCreationDefaultsResult(settings.DefaultInspectionIntervalMonths);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceCreationDefaultsResult>.Failure(operation.Errors.ToArray());
        }

        return defaults is null
            ? OperationResult<MedicalDeviceCreationDefaultsResult>.Failure(new ResultError(
                "MedicalDevices.CreationDefaultsQueryFailed",
                "Das Standardprüfintervall konnte nicht geladen werden.",
                ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceCreationDefaultsResult>.Success(defaults);
    }
}