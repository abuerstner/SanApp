using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SanApp.Application.Identity;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Identity;

public sealed class IdentitySessionValidator(
    UserManager<SanAppIdentityUser> userManager,
    AppDbContext dbContext) : IIdentitySessionValidator
{
    public async Task<bool> IsValidAsync(
        Guid identityUserId,
        string? securityStamp,
        bool mustChangeBootstrapPassword,
        CancellationToken cancellationToken = default)
    {
        if (identityUserId == Guid.Empty || string.IsNullOrEmpty(securityStamp))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(identityUserId.ToString()).ConfigureAwait(false);
        if (user is null || user.MustChangeBootstrapPassword != mustChangeBootstrapPassword)
        {
            return false;
        }

        var currentSecurityStamp = await userManager.GetSecurityStampAsync(user).ConfigureAwait(false);
        if (!string.Equals(currentSecurityStamp, securityStamp, StringComparison.Ordinal))
        {
            return false;
        }

        return await dbContext.ProgramUsers
            .AnyAsync(
                programUser => programUser.IdentityUserId == identityUserId
                    && programUser.Status == ProgramUserStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
