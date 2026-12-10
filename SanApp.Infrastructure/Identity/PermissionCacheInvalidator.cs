using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Results;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Identity;

public sealed class PermissionCacheInvalidator(
    AppDbContext dbContext,
    UserManager<SanAppIdentityUser> userManager) : IPermissionCacheInvalidator
{
    public async Task<OperationResult> InvalidateProgramUserAsync(
        ProgramUserId programUserId,
        CancellationToken cancellationToken = default)
    {
        var identityUserId = await dbContext.ProgramUsers
            .Where(user => user.Id == programUserId)
            .Select(user => (Guid?)user.IdentityUserId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (identityUserId is null)
        {
            return AccountNotFound();
        }

        return await UpdateSecurityStampAsync(identityUserId.Value).ConfigureAwait(false);
    }

    public async Task<OperationResult> InvalidateRoleAsync(
        RoleId roleId,
        CancellationToken cancellationToken = default)
    {
        var identityUserIds = await (
                from assignment in dbContext.ProgramUserRoles
                join user in dbContext.ProgramUsers on assignment.ProgramUserId equals user.Id
                where assignment.RoleId == roleId
                select user.IdentityUserId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var identityUserId in identityUserIds)
        {
            var result = await UpdateSecurityStampAsync(identityUserId).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                return result;
            }
        }

        return OperationResult.Success();
    }

    private async Task<OperationResult> UpdateSecurityStampAsync(Guid identityUserId)
    {
        var user = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (user is null)
        {
            return AccountNotFound();
        }

        var result = await userManager.UpdateSecurityStampAsync(user).ConfigureAwait(false);
        return result.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(new ResultError(
                "Authorization.SessionInvalidationFailed",
                "Die betroffenen Anmeldesitzungen konnten nicht aktualisiert werden.",
                ResultErrorType.Unavailable));
    }

    private static OperationResult AccountNotFound() => OperationResult.Failure(new ResultError(
        "Authorization.IdentityAccountNotFound",
        "Der zugehörige Benutzerzugang wurde nicht gefunden.",
        ResultErrorType.Unavailable));
}
