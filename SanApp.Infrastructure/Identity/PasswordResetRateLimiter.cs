using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Results;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Identity;

public sealed class PasswordResetRateLimiter(
    AppDbContext dbContext,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<PasswordResetRateLimiter> logger)
{
    private static readonly ActivitySource ActivitySource = new("SanApp.Infrastructure");
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(60);
    private const int AccountLimit = 3;
    private const int ClientLimit = 10;

    public async Task<OperationResult<bool>> TryAcquireAsync(
        string email,
        string clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySource.StartActivity("password-reset.rate-limit", ActivityKind.Internal);
        activity?.SetTag("operation.kind", "rate-limit");
        if (!EmailAddress.TryCreate(email, out var address)
            || !IPAddress.TryParse(clientIpAddress, out var ipAddress))
        {
            return OperationResult<bool>.Failure(new ResultError(
                "PasswordReset.InvalidRequest", "Die Anfrage konnte nicht verarbeitet werden.", ResultErrorType.Validation));
        }

        var key = configuration["Identity:PasswordRecovery:RateLimitKey"];
        if (string.IsNullOrWhiteSpace(key))
        {
            return StoreUnavailable();
        }

        var emailFingerprint = CreateFingerprint(key, $"email:{address!.Value.ToUpperInvariant()}");
        var ipFingerprint = CreateFingerprint(key, $"ip:{ipAddress!.MapToIPv6()}");
        var now = timeProvider.GetUtcNow();
        var cutoff = now - Window;

        try
        {
            await using var transaction = await dbContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            var expiredHits = await dbContext.Set<PasswordResetRateLimitHit>()
                .Where(hit => (hit.Fingerprint == emailFingerprint || hit.Fingerprint == ipFingerprint)
                    && hit.OccurredAtUtc <= cutoff.UtcDateTime)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            dbContext.RemoveRange(expiredHits);
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var accountCount = await dbContext.Set<PasswordResetRateLimitHit>()
                .CountAsync(hit => hit.Fingerprint == emailFingerprint && hit.OccurredAtUtc > cutoff.UtcDateTime, cancellationToken)
                .ConfigureAwait(false);
            var clientCount = await dbContext.Set<PasswordResetRateLimitHit>()
                .CountAsync(hit => hit.Fingerprint == ipFingerprint && hit.OccurredAtUtc > cutoff.UtcDateTime, cancellationToken)
                .ConfigureAwait(false);

            if (accountCount >= AccountLimit || clientCount >= ClientLimit)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return OperationResult<bool>.Success(false);
            }

            dbContext.Add(new PasswordResetRateLimitHit(emailFingerprint, now));
            dbContext.Add(new PasswordResetRateLimitHit(ipFingerprint, now));
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException)
        {
            logger.LogError(exception, "Password reset rate-limit storage is unavailable.");
            return StoreUnavailable();
        }
    }

    private static string CreateFingerprint(string key, string value)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash);
    }

    private static OperationResult<bool> StoreUnavailable() => OperationResult<bool>.Failure(new ResultError(
        "PasswordReset.RateLimitStoreUnavailable",
        "Der Passwort-Reset ist derzeit nicht verfügbar.",
        ResultErrorType.Unavailable));
}
