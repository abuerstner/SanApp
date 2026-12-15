using System.Data;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Email;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.MedicalDevices;

public sealed class MedicalDeviceNotificationDeliveryProcessor(
    IDbContextFactory<AppDbContext> dbContextFactory,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    ILogger<MedicalDeviceNotificationDeliveryProcessor> logger)
{
    private const int MaximumMessagesPerRun = 20;
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan LeaseRenewalInterval = TimeSpan.FromSeconds(30);

    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var processed = 0;
        while (processed < MaximumMessagesPerRun)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var claim = await ClaimNextAsync(cancellationToken).ConfigureAwait(false);
            if (claim is null)
            {
                break;
            }

            await ProcessClaimAsync(claim, cancellationToken).ConfigureAwait(false);
            processed++;
        }

        return processed;
    }

    private async Task<ClaimedDelivery?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            .ConfigureAwait(false);

        var claimId = Guid.NewGuid();
        var now = timeProvider.GetUtcNow();
        var leaseExpiresAtUtc = now.Add(LeaseDuration);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = """
            WITH candidate AS (
                SELECT "Id"
                FROM "MedicalDeviceNotificationDeliveries"
                WHERE "SentAtUtc" IS NULL
                    AND "DiscardedAtUtc" IS NULL
                    AND "NextAttemptAtUtc" <= @now
                    AND ("LeaseExpiresAtUtc" IS NULL OR "LeaseExpiresAtUtc" <= @now)
                ORDER BY "NextAttemptAtUtc", "Id"
                LIMIT 1
                FOR UPDATE SKIP LOCKED
            )
            UPDATE "MedicalDeviceNotificationDeliveries" AS delivery
            SET "ClaimId" = @claimId,
                "LeaseExpiresAtUtc" = @leaseExpiresAtUtc
            FROM candidate
            WHERE delivery."Id" = candidate."Id"
            RETURNING delivery."Id", delivery."TransitionId", delivery."ProgramUserId", delivery."AttemptCount"
            """;
        AddParameter(command, "now", now);
        AddParameter(command, "claimId", claimId);
        AddParameter(command, "leaseExpiresAtUtc", leaseExpiresAtUtc);

        ClaimedDelivery? claim = null;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                claim = new ClaimedDelivery(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    new ProgramUserId(reader.GetGuid(2)),
                    reader.GetInt32(3),
                    claimId);
            }
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return claim;
    }

    private async Task ProcessClaimAsync(ClaimedDelivery claim, CancellationToken cancellationToken)
    {
        using var processingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var leaseRenewal = MaintainLeaseAsync(claim, processingCancellation);
        try
        {
            var message = await CreateCurrentMessageAsync(claim, processingCancellation.Token).ConfigureAwait(false);
            if (message is null)
            {
                await MarkDiscardedAsync(claim, "MedicalDevices.StaleNotification", processingCancellation.Token)
                    .ConfigureAwait(false);
                return;
            }

            var result = await emailSender.SendAsync(message, processingCancellation.Token).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                await MarkSentAsync(claim, processingCancellation.Token).ConfigureAwait(false);
                return;
            }

            var errorCode = result.Errors.FirstOrDefault()?.Code ?? "Email.DeliveryFailed";
            logger.LogWarning(
                "Medical-device notification delivery {DeliveryId} failed with {ErrorCode}.",
                claim.DeliveryId,
                errorCode);
            await ScheduleRetryAsync(claim, errorCode, processingCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation(
                "Medical-device notification delivery {DeliveryId} lost its claim before completion.",
                claim.DeliveryId);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Medical-device notification delivery {DeliveryId} failed unexpectedly.", claim.DeliveryId);
            await ScheduleRetryAsync(claim, "Email.DeliveryFailed", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            processingCancellation.Cancel();
            try
            {
                await leaseRenewal.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (processingCancellation.IsCancellationRequested)
            {
            }
        }
    }

    private async Task<EmailMessage?> CreateCurrentMessageAsync(
        ClaimedDelivery claim,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);
        var synchronizer = new MedicalDeviceStatusSynchronizer(
            dbContext,
            new BerlinMedicalDeviceClock(timeProvider),
            new PostgresMedicalDeviceSynchronizationLock(dbContext));
        var synchronization = await synchronizer.SynchronizeAsync(cancellationToken).ConfigureAwait(false);
        if (!synchronization.IsSuccess)
        {
            throw new InvalidOperationException("Der Gerätestatus konnte vor dem Versand nicht aktualisiert werden.");
        }

        var now = timeProvider.GetUtcNow();
        var deliveryIsClaimed = await dbContext.MedicalDeviceNotificationDeliveries.AnyAsync(delivery =>
                delivery.Id == claim.DeliveryId
                && delivery.ClaimId == claim.ClaimId
                && delivery.LeaseExpiresAtUtc.HasValue
                && delivery.LeaseExpiresAtUtc.Value > now
                && delivery.SentAtUtc == null
                && delivery.DiscardedAtUtc == null,
                cancellationToken)
            .ConfigureAwait(false);
        if (!deliveryIsClaimed)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var transition = await dbContext.MedicalDeviceNotificationTransitions.SingleOrDefaultAsync(candidate =>
                candidate.Id == claim.TransitionId && candidate.IsCurrent,
                cancellationToken)
            .ConfigureAwait(false);
        if (transition is null)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var device = await dbContext.MedicalDevices.SingleOrDefaultAsync(
                candidate => candidate.Id == transition.DeviceId,
                cancellationToken)
            .ConfigureAwait(false);
        if (device is null
            || device.Status != transition.Status
            || device.Status is not (DeviceStatus.DueSoon or DeviceStatus.Overdue))
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var programUser = await dbContext.ProgramUsers.SingleOrDefaultAsync(
                candidate => candidate.Id == claim.ProgramUserId,
                cancellationToken)
            .ConfigureAwait(false);
        if (programUser is null
            || programUser.Status != ProgramUserStatus.Active
            || !await MedicalDeviceNotificationRecipientResolver.HasActiveNotificationPermissionAsync(
                dbContext, claim.ProgramUserId, cancellationToken).ConfigureAwait(false))
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var statusText = device.Status == DeviceStatus.DueSoon ? "bald fällig" : "überfällig / gesperrt";
        var dueDate = device.NextInspectionDueDate.ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE"));
        var body = new StringBuilder()
            .Append("Das medizinische Gerät mit der Inventarnummer ")
            .Append(device.InventoryNumber.Value)
            .Append(" ist ")
            .Append(statusText)
            .Append(". Das nächste Prüfdatum ist der ")
            .Append(dueDate)
            .Append('.')
            .ToString();
        var message = new EmailMessage(
            programUser.Email.Value,
            "Fälligkeitswarnung für ein medizinisches Gerät",
            body);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return message;
    }

    private async Task MaintainLeaseAsync(ClaimedDelivery claim, CancellationTokenSource processingCancellation)
    {
        using var timer = new PeriodicTimer(LeaseRenewalInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(processingCancellation.Token).ConfigureAwait(false))
            {
                await using var dbContext = await dbContextFactory
                    .CreateDbContextAsync(processingCancellation.Token)
                    .ConfigureAwait(false);
                var now = timeProvider.GetUtcNow();
                var updated = await dbContext.Database.ExecuteSqlAsync($"""
                    UPDATE "MedicalDeviceNotificationDeliveries"
                    SET "LeaseExpiresAtUtc" = {now.Add(LeaseDuration)}
                    WHERE "Id" = {claim.DeliveryId}
                        AND "ClaimId" = {claim.ClaimId}
                        AND "LeaseExpiresAtUtc" > {now}
                        AND "SentAtUtc" IS NULL
                        AND "DiscardedAtUtc" IS NULL
                    """, processingCancellation.Token).ConfigureAwait(false);
                if (updated != 1)
                {
                    processingCancellation.Cancel();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (processingCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not renew lease for medical-device notification {DeliveryId}.", claim.DeliveryId);
            processingCancellation.Cancel();
        }
    }

    private async Task MarkSentAsync(ClaimedDelivery claim, CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        await dbContext.Database.ExecuteSqlAsync($"""
            UPDATE "MedicalDeviceNotificationDeliveries"
            SET "SentAtUtc" = {now}, "ClaimId" = NULL, "LeaseExpiresAtUtc" = NULL, "LastError" = NULL
            WHERE "Id" = {claim.DeliveryId} AND "ClaimId" = {claim.ClaimId} AND "LeaseExpiresAtUtc" > {now}
            """, cancellationToken).ConfigureAwait(false);
    }

    private async Task MarkDiscardedAsync(
        ClaimedDelivery claim,
        string reason,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        await dbContext.Database.ExecuteSqlAsync($"""
            UPDATE "MedicalDeviceNotificationDeliveries"
            SET "DiscardedAtUtc" = {now}, "ClaimId" = NULL, "LeaseExpiresAtUtc" = NULL, "LastError" = {reason}
            WHERE "Id" = {claim.DeliveryId} AND "ClaimId" = {claim.ClaimId} AND "LeaseExpiresAtUtc" > {now}
            """, cancellationToken).ConfigureAwait(false);
    }

    private async Task ScheduleRetryAsync(
        ClaimedDelivery claim,
        string errorCode,
        CancellationToken cancellationToken)
    {
        var delayMinutes = Math.Min(1 << Math.Min(claim.AttemptCount, 8), 360);
        var now = timeProvider.GetUtcNow();
        var nextAttemptAtUtc = now.AddMinutes(delayMinutes);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await dbContext.Database.ExecuteSqlAsync($"""
            UPDATE "MedicalDeviceNotificationDeliveries"
            SET "AttemptCount" = "AttemptCount" + 1,
                "NextAttemptAtUtc" = {nextAttemptAtUtc},
                "ClaimId" = NULL,
                "LeaseExpiresAtUtc" = NULL,
                "LastError" = {errorCode}
            WHERE "Id" = {claim.DeliveryId} AND "ClaimId" = {claim.ClaimId} AND "LeaseExpiresAtUtc" > {now}
            """, cancellationToken).ConfigureAwait(false);
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private sealed record ClaimedDelivery(
        Guid DeliveryId,
        Guid TransitionId,
        ProgramUserId ProgramUserId,
        int AttemptCount,
        Guid ClaimId);
}