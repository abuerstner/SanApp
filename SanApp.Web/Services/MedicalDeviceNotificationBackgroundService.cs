using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Persistence;
using SanApp.Application.MedicalDevices;
using SanApp.Infrastructure.MedicalDevices;

namespace SanApp.Web.Services;

public sealed class MedicalDeviceNotificationBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<MedicalDeviceNotificationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan SynchronizationInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SynchronizationInterval);
        do
        {
            try
            {
                await ProcessCycleAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The medical-device notification cycle failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task ProcessCycleAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var synchronizer = scope.ServiceProvider.GetRequiredService<IMedicalDeviceStatusSynchronizer>();
        var synchronization = await unitOfWork.ExecuteInTransactionAsync(
            synchronizer.SynchronizeAsync,
            cancellationToken).ConfigureAwait(false);
        if (!synchronization.IsSuccess)
        {
            logger.LogWarning(
                "Medical-device status synchronization failed: {ErrorCodes}.",
                string.Join(", ", synchronization.Errors.Select(error => error.Code)));
            return;
        }

        var processor = scope.ServiceProvider.GetRequiredService<MedicalDeviceNotificationDeliveryProcessor>();
        await processor.ProcessPendingAsync(cancellationToken).ConfigureAwait(false);
    }
}