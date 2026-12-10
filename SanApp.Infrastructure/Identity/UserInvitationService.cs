using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using SanApp.Application.Common.Email;
using SanApp.Application.Common.Results;
using SanApp.Application.Users;

namespace SanApp.Infrastructure.Identity;

public sealed class UserInvitationService(
    UserManager<SanAppIdentityUser> userManager,
    IEmailSender emailSender,
    IConfiguration configuration) : IUserInvitationService
{
    private const string TokenPurposePrefix = "ProgramUserInvitation:";

    public TimeSpan InvitationLifetime => configuration.GetValue<TimeSpan?>("Identity:Invitation:Lifetime")
        ?? TimeSpan.FromHours(72);

    public async Task<OperationResult> SendInvitationAsync(
        Guid identityUserId,
        string email,
        string firstName,
        int generation,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (generation <= 0 || expiresAtUtc <= DateTimeOffset.UtcNow)
        {
            return InvalidInvitation();
        }

        var identityUser = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (identityUser is null
            || identityUser.EmailConfirmed
            || identityUser.PasswordHash is not null
            || !string.Equals(identityUser.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            return InvalidInvitation();
        }

        var token = await userManager.GenerateUserTokenAsync(
            identityUser,
            InvitationTokenProvider.ProviderName,
            GetTokenPurpose(generation)).ConfigureAwait(false);
        var publicBaseUrl = configuration["Identity:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(publicBaseUrl)
            || !Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps)
        {
            return OperationResult.Failure(new ResultError(
                "Identity.PublicBaseUrlInvalid",
                "Der sichere Einladungslink konnte nicht erstellt werden.",
                ResultErrorType.Unavailable));
        }

        var invitationUri = new Uri(baseUri, $"account/activate?uid={Uri.EscapeDataString(identityUser.Id.ToString())}&generation={generation.ToString(CultureInfo.InvariantCulture)}&token={Uri.EscapeDataString(token)}");
        var message = new EmailMessage(
            identityUser.Email!,
            "Einladung zur Sanitätsdienstverwaltung",
            $"Hallo {firstName},\n\nSie wurden zur Sanitätsdienstverwaltung eingeladen. Aktivieren Sie Ihr Benutzerkonto über diesen Link:\n{invitationUri}\n\nDer Link ist bis zum {expiresAtUtc.ToLocalTime():dd.MM.yyyy HH:mm} Uhr gültig.");
        return await emailSender.SendAsync(message, cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult> AcceptInvitationAsync(
        Guid identityUserId,
        int generation,
        string token,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var identityUser = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (identityUser is null || identityUser.EmailConfirmed || identityUser.PasswordHash is not null)
        {
            return InvalidInvitation();
        }

        var validToken = await userManager.VerifyUserTokenAsync(
            identityUser,
            InvitationTokenProvider.ProviderName,
            GetTokenPurpose(generation),
            token).ConfigureAwait(false);
        if (!validToken)
        {
            return InvalidInvitation();
        }

        var passwordResult = await userManager.AddPasswordAsync(identityUser, password).ConfigureAwait(false);
        if (!passwordResult.Succeeded)
        {
            return OperationResult.Failure(new ResultError(
                "Identity.PasswordPolicyFailed",
                "Das Passwort erfüllt nicht die erforderlichen Sicherheitsregeln.",
                ResultErrorType.Validation));
        }

        identityUser.EmailConfirmed = true;
        var updateResult = await userManager.UpdateAsync(identityUser).ConfigureAwait(false);
        return updateResult.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(new ResultError(
                "Identity.InvitationActivationFailed",
                "Das Benutzerkonto konnte nicht aktiviert werden.",
                ResultErrorType.Unavailable));
    }

    private static string GetTokenPurpose(int generation) =>
        $"{TokenPurposePrefix}{generation.ToString(CultureInfo.InvariantCulture)}";

    private static OperationResult InvalidInvitation() => OperationResult.Failure(new ResultError(
        "Users.InvitationInvalid",
        "Der Einladungslink ist ungültig oder abgelaufen.",
        ResultErrorType.NotFound));
}
