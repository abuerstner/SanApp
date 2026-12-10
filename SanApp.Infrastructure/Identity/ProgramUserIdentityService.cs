using Microsoft.AspNetCore.Identity;
using SanApp.Application.Common.Results;
using SanApp.Application.Users;
using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Identity;

public sealed class ProgramUserIdentityService(UserManager<SanAppIdentityUser> userManager)
    : IProgramUserIdentityService
{
    public async Task<OperationResult<Guid>> CreatePendingUserAsync(
        ProgramUserId programUserId,
        EmailAddress email,
        CancellationToken cancellationToken = default)
    {
        var identityUser = new SanAppIdentityUser
        {
            Id = Guid.NewGuid(),
            ProgramUserId = programUserId.Value,
            Email = email.Value,
            UserName = email.Value,
            EmailConfirmed = false,
            LockoutEnabled = true
        };
        var identityResult = await userManager.CreateAsync(identityUser).ConfigureAwait(false);
        if (identityResult.Succeeded)
        {
            return OperationResult<Guid>.Success(identityUser.Id);
        }

        var duplicate = identityResult.Errors.Any(error =>
            error.Code is "DuplicateEmail" or "DuplicateUserName");
        return OperationResult<Guid>.Failure(new ResultError(
            duplicate ? "Users.EmailAlreadyExists" : "Users.IdentityProvisioningFailed",
            duplicate
                ? "Für diese E-Mail-Adresse ist bereits ein Benutzer vorhanden."
                : "Der Benutzerzugang konnte nicht erstellt werden.",
            duplicate ? ResultErrorType.Conflict : ResultErrorType.Unavailable));
    }

    public async Task<OperationResult> SetAccountLockedAsync(
        Guid identityUserId,
        bool isLocked,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var identityUser = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (identityUser is null)
        {
            return OperationResult.Failure(new ResultError(
                "Users.IdentityAccountNotFound",
                "Der Benutzerzugang wurde nicht gefunden.",
                ResultErrorType.NotFound));
        }

        identityUser.LockoutEnabled = true;
        var lockoutResult = await userManager.SetLockoutEndDateAsync(
            identityUser,
            isLocked ? DateTimeOffset.MaxValue : null).ConfigureAwait(false);
        if (!lockoutResult.Succeeded)
        {
            return OperationResult.Failure(new ResultError(
                "Users.IdentityLockUpdateFailed",
                "Der Kontozugriff konnte nicht aktualisiert werden.",
                ResultErrorType.Unavailable));
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(identityUser).ConfigureAwait(false);
        return stampResult.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(new ResultError(
                "Users.IdentitySessionInvalidationFailed",
                "Die aktiven Sitzungen konnten nicht aktualisiert werden.",
                ResultErrorType.Unavailable));
    }

    public async Task<OperationResult> DeleteUserAsync(
        Guid identityUserId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var identityUser = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (identityUser is null)
        {
            return OperationResult.Failure(new ResultError(
                "Users.IdentityAccountNotFound",
                "Der Benutzerzugang wurde nicht gefunden.",
                ResultErrorType.NotFound));
        }

        var deleteResult = await userManager.DeleteAsync(identityUser).ConfigureAwait(false);
        return deleteResult.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(new ResultError(
                "Users.IdentityDeletionFailed",
                "Der Benutzerzugang konnte nicht gelöscht werden.",
                ResultErrorType.Unavailable));
    }
}
