using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public static class IdentityClaimTypes
{
    public const string BootstrapPasswordChangeRequired = "sanapp:bootstrap-password-change-required";
}

public sealed record SignInOutcome(bool MustChangeBootstrapPassword);

public interface IIdentityAuthenticationService
{
    Task<OperationResult<SignInOutcome>> SignInAsync(
        string email,
        string password,
        bool rememberMe,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ChangeBootstrapPasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SignOutAsync(CancellationToken cancellationToken = default);
}
