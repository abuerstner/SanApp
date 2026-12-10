using Cortex.Mediator;
using Microsoft.AspNetCore.Authorization;
using SanApp.Application.Permissions;

namespace SanApp.Web.Authorization;

public sealed class PermissionAuthorizationHandler(IMediator mediator)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var result = await mediator.QueryAsync(new GetCurrentUserPermissionsQuery()).ConfigureAwait(false);
        if (result.IsSuccess && result.Value is { } permissions && permissions.Contains(requirement.PermissionKey))
        {
            context.Succeed(requirement);
        }
    }
}
