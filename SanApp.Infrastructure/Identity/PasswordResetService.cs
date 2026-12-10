using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Email;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;

namespace SanApp.Infrastructure.Identity;

public sealed class PasswordResetService(
    UserManager<SanAppIdentityUser> userManager,
    IEmailSender emailSender,
    PasswordResetRateLimiter rateLimiter,
    IConfiguration configuration,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    public async Task<OperationResult> RequestAsync(
        string email,
        string clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        var rateLimitResult = await rateLimiter.TryAcquireAsync(email, clientIpAddress, cancellationToken)
            .ConfigureAwait(false);
        if (!rateLimitResult.IsSuccess)
        {
            return OperationResult.Failure(rateLimitResult.Errors.ToArray());
        }

        if (rateLimitResult.Value != true)
        {
            logger.LogInformation("Password reset request was rate limited.");
            return OperationResult.Success();
        }

        var user = await userManager.FindByEmailAsync(email.Trim()).ConfigureAwait(false);
        if (user is null || !user.EmailConfirmed || user.PasswordHash is null)
        {
            return OperationResult.Success();
        }

        var publicBaseUrl = configuration["Identity:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(publicBaseUrl)
            || !Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps)
        {
            return OperationResult.Failure(new ResultError(
                "PasswordReset.PublicBaseUrlInvalid",
                "Der sichere Wiederherstellungslink konnte nicht erstellt werden.",
                ResultErrorType.Unavailable));
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user).ConfigureAwait(false);
        var resetUri = new Uri(baseUri,
            $"account/reset-password?uid={Uri.EscapeDataString(user.Id.ToString())}&token={Uri.EscapeDataString(token)}");
        var message = new EmailMessage(
            user.Email!,
            "Passwort für die Sanitätsdienstverwaltung zurücksetzen",
            $"Guten Tag,\n\nüber diesen sicheren Link können Sie ein neues Passwort festlegen:\n{resetUri}\n\nWenn Sie diese Anfrage nicht gestellt haben, können Sie diese E-Mail ignorieren.");
        var deliveryResult = await emailSender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        if (!deliveryResult.IsSuccess)
        {
            logger.LogWarning("Password reset email delivery failed. Error codes: {ErrorCodes}",
                string.Join(", ", deliveryResult.Errors.Select(error => error.Code)));
        }

        return deliveryResult;
    }

    public async Task<OperationResult> CompleteAsync(
        Guid identityUserId,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(identityUserId.ToString())
            .ConfigureAwait(false);
        if (user is null)
        {
            return InvalidReset();
        }

        var resetResult = await userManager.ResetPasswordAsync(user, token, newPassword).ConfigureAwait(false);
        if (!resetResult.Succeeded)
        {
            return InvalidReset();
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        if (!stampResult.Succeeded)
        {
            logger.LogError("Password reset succeeded but security-stamp rotation failed for an identity account.");
            return OperationResult.Failure(new ResultError(
                "PasswordReset.SessionInvalidationFailed",
                "Das Passwort wurde geändert, die bestehenden Sitzungen konnten jedoch nicht sicher beendet werden.",
                ResultErrorType.Unavailable));
        }

        return OperationResult.Success();
    }

    private static OperationResult InvalidReset() => OperationResult.Failure(new ResultError(
        "PasswordReset.InvalidOrExpired",
        "Der Wiederherstellungslink ist ungültig oder abgelaufen. Fordern Sie einen neuen Link an.",
        ResultErrorType.Validation));
}
