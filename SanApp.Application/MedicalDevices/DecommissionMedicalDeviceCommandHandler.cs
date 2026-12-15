using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Results;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class DecommissionMedicalDeviceCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IRepository<MedicalDeviceSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IMedicalDeviceClock clock,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : ICommandHandler<DecommissionMedicalDeviceCommand, OperationResult>
{
    public Task<OperationResult> Handle(DecommissionMedicalDeviceCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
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
                    new MedicalDeviceByIdSpecification(new MedicalDeviceId(command.Id)), token)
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

            return device.Decommission(clock.GetCurrentDate(), settings.WarningMonths)
                ? OperationResult.Success()
                : OperationResult.Failure(new ResultError(
                    "MedicalDevices.DecommissionUnavailable",
                    "Das Gerät ist bereits ausgemustert.",
                    ResultErrorType.Conflict));
        }, cancellationToken);
}