using Microsoft.AspNetCore.Authorization;
using SanApp.Application.Identity;

namespace SanApp.Web.Authorization;

public sealed class BootstrapPasswordChangeHandler
    : AuthorizationHandler<BootstrapPasswordChangeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        BootstrapPasswordChangeRequirement requirement)
    {
        if (!context.User.HasClaim(IdentityClaimTypes.BootstrapPasswordChangeRequired, "true"))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
