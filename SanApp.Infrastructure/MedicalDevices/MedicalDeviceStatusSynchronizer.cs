using Microsoft.EntityFrameworkCore;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Domain.MedicalDevices;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.MedicalDevices;

public sealed class MedicalDeviceStatusSynchronizer(
    AppDbContext dbContext,
    IMedicalDeviceClock clock,
    IMedicalDeviceSynchronizationLock synchronizationLock)
    : IMedicalDeviceStatusSynchronizer
{
    public async Task<OperationResult> SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        await synchronizationLock.AcquireAsync(cancellationToken).ConfigureAwait(false);

        var settings = await dbContext.MedicalDeviceSettings
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (settings is null)
        {
            return OperationResult.Failure(new ResultError(
                "MedicalDevices.SettingsUnavailable",
                "Die zentralen Geräteeinstellungen sind nicht verfügbar.",
                ResultErrorType.Unavailable));
        }

        var state = await dbContext.MedicalDeviceStatusSyncStates
            .SingleOrDefaultAsync(syncState => syncState.Id == 1, cancellationToken)
            .ConfigureAwait(false);
        if (state is null)
        {
            return OperationResult.Failure(new ResultError(
                "MedicalDevices.StatusSynchronizationUnavailable",
                "Der Gerätestatus kann derzeit nicht aktualisiert werden.",
                ResultErrorType.Unavailable));
        }

        var currentDate = clock.GetCurrentDate();
        if (state.LastSynchronizedDate == currentDate && state.WarningMonths == settings.WarningMonths)
        {
            return OperationResult.Success();
        }

        var devices = await dbContext.MedicalDevices.ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var device in devices)
        {
            device.RefreshStatusCache(currentDate, settings.WarningMonths);
        }

        state.MarkSynchronized(currentDate, settings.WarningMonths);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success();
    }
}