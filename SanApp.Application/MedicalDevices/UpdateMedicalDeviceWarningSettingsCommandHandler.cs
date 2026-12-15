using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceWarningSettingsCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : ICommandHandler<UpdateMedicalDeviceWarningSettingsCommand, OperationResult<MedicalDeviceWarningSettingsResult>>
{
    public async Task<OperationResult<MedicalDeviceWarningSettingsResult>> Handle(
        UpdateMedicalDeviceWarningSettingsCommand command,
        CancellationToken cancellationToken)
    {
        MedicalDeviceWarningSettingsResult? updatedSettings = null;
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
                return SettingsUnavailable();
            }

            if (!settings.Update(command.WarningMonths, command.DefaultInspectionIntervalMonths))
            {
                return InvalidSettings();
            }

            synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            updatedSettings = new MedicalDeviceWarningSettingsResult(
                settings.WarningMonths,
                settings.DefaultInspectionIntervalMonths);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceWarningSettingsResult>.Failure(operation.Errors.ToArray());
        }

        return updatedSettings is null
            ? OperationResult<MedicalDeviceWarningSettingsResult>.Failure(new ResultError(
                "MedicalDevices.SettingsUpdateFailed",
                "Die Geräteeinstellungen konnten nicht gespeichert werden.",
                ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceWarningSettingsResult>.Success(updatedSettings);
    }

    private static OperationResult InvalidSettings() => OperationResult.Failure(new ResultError(
        "MedicalDevices.InvalidSettings",
        "Die Vorwarnzeit muss mindestens null und das Standardprüfintervall mindestens einen Monat betragen.",
        ResultErrorType.Validation));

    private static OperationResult SettingsUnavailable() => OperationResult.Failure(new ResultError(
        "MedicalDevices.SettingsUnavailable",
        "Die zentralen Geräteeinstellungen sind nicht verfügbar.",
        ResultErrorType.Unavailable));
}