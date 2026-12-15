using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class RecordDeviceInspectionCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceClock clock,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : ICommandHandler<RecordDeviceInspectionCommand, OperationResult>
{
    public Task<OperationResult> Handle(
        RecordDeviceInspectionCommand command,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesInspect, token)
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

            var deviceId = new MedicalDeviceId(command.MedicalDeviceId);
            var device = await devices.FirstOrDefaultAsync(new MedicalDeviceByIdSpecification(deviceId, true), token)
                .ConfigureAwait(false);
            if (device is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.NotFound", "Das Gerät wurde nicht gefunden.", ResultErrorType.NotFound));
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

            if (!device.TryRecordInspection(
                    command.InspectionDate,
                    command.InspectorOrOrganization,
                    command.Outcome,
                    command.InspectionTypeAndNotes,
                    clock.GetCurrentDate(),
                    settings.WarningMonths,
                    out _,
                    out var error))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InspectionUnavailable",
                    error ?? "Die Prüfung konnte nicht erfasst werden.",
                    device.IsDecommissioned ? ResultErrorType.Conflict : ResultErrorType.Validation));
            }

            return OperationResult.Success();
        }, cancellationToken);
}