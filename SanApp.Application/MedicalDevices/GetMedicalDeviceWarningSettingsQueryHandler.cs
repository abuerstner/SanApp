using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceWarningSettingsQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetMedicalDeviceWarningSettingsQuery, OperationResult<MedicalDeviceWarningSettingsResult>>
{
    public async Task<OperationResult<MedicalDeviceWarningSettingsResult>> Handle(
        GetMedicalDeviceWarningSettingsQuery query,
        CancellationToken cancellationToken)
    {
        MedicalDeviceWarningSettingsResult? settingsResult = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesConfigure, token)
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

            settingsResult = new MedicalDeviceWarningSettingsResult(
                settings.WarningMonths,
                settings.DefaultInspectionIntervalMonths);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceWarningSettingsResult>.Failure(operation.Errors.ToArray());
        }

        return settingsResult is null
            ? OperationResult<MedicalDeviceWarningSettingsResult>.Failure(new ResultError(
                "MedicalDevices.SettingsQueryFailed",
                "Die Geräteeinstellungen konnten nicht geladen werden.",
                ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceWarningSettingsResult>.Success(settingsResult);
    }
}