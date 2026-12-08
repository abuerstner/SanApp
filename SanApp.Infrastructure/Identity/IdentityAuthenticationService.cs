using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Identity;

public sealed class IdentityAuthenticationService(
    UserManager<SanAppIdentityUser> userManager,
    SignInManager<SanAppIdentityUser> signInManager,
    AppDbContext dbContext) : IIdentityAuthenticationService
{
    public async Task<OperationResult<SignInOutcome>> SignInAsync(
        string email,
        string password,
        bool rememberMe,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email).ConfigureAwait(false);
        if (user is null)
        {
            return InvalidCredentials();
        }

        var programUserIsActive = await dbContext.ProgramUsers
            .AnyAsync(
                programUser => programUser.IdentityUserId == user.Id && programUser.Status == ProgramUserStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (!programUserIsActive)
        {
            return InvalidCredentials();
        }

        var signInResult = await signInManager.PasswordSignInAsync(
                user,
                password,
                rememberMe,
                lockoutOnFailure: true)
            .ConfigureAwait(false);
        if (!signInResult.Succeeded)
        {
            return InvalidCredentials();
        }

        return OperationResult<SignInOutcome>.Success(new SignInOutcome(user.MustChangeBootstrapPassword));
    }

    public async Task<OperationResult> ChangeBootstrapPasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.GetUserAsync(signInManager.Context.User).ConfigureAwait(false);
        if (user is null || !user.MustChangeBootstrapPassword)
        {
            return OperationResult.Failure(new ResultError(
                "Authentication.BootstrapPasswordChangeNotRequired",
                "Für dieses Konto ist kein initialer Passwortwechsel erforderlich.",
                ResultErrorType.Forbidden));
        }

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            .ConfigureAwait(false);
        var passwordResult = await userManager.ChangePasswordAsync(user, currentPassword, newPassword)
            .ConfigureAwait(false);
        if (!passwordResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return PasswordChangeFailure();
        }

        user.MustChangeBootstrapPassword = false;
        var updateResult = await userManager.UpdateAsync(user).ConfigureAwait(false);
        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return PasswordChangeFailure();
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        await signInManager.RefreshSignInAsync(user).ConfigureAwait(false);
        return OperationResult.Success();
    }

    public async Task<OperationResult> SignOutAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await signInManager.SignOutAsync().ConfigureAwait(false);
        return OperationResult.Success();
    }

    private static OperationResult PasswordChangeFailure() =>
        OperationResult.Failure(new ResultError(
            "Identity.PasswordChangeFailed",
            "Das aktuelle Passwort ist falsch oder das neue Passwort erfüllt die Anforderungen nicht.",
            ResultErrorType.Validation));

    private static OperationResult<SignInOutcome> InvalidCredentials() =>
        OperationResult<SignInOutcome>.Failure(new ResultError(
            "Authentication.InvalidCredentials",
            "Die Anmeldung ist fehlgeschlagen. Prüfen Sie Ihre Zugangsdaten.",
            ResultErrorType.Unauthorized));
}
