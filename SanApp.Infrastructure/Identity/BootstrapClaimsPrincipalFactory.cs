using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SanApp.Application.Identity;

namespace SanApp.Infrastructure.Identity;

public sealed class BootstrapClaimsPrincipalFactory(
    UserManager<SanAppIdentityUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<SanAppIdentityUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(SanAppIdentityUser user)
    {
        var identity = await base.GenerateClaimsAsync(user).ConfigureAwait(false);
        if (user.MustChangeBootstrapPassword)
        {
            identity.AddClaim(new Claim(IdentityClaimTypes.BootstrapPasswordChangeRequired, "true"));
        }

        return identity;
    }
}
