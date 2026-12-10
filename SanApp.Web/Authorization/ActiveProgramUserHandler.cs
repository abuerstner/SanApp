using Cortex.Mediator;
using Microsoft.AspNetCore.Authorization;
using SanApp.Application.Authorization;

namespace SanApp.Web.Authorization;

public sealed class ActiveProgramUserHandler(IMediator mediator)
    : AuthorizationHandler<ActiveProgramUserRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveProgramUserRequirement requirement)
    {
        var result = await mediator.QueryAsync(new GetActiveProgramUserQuery()).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            context.Succeed(requirement);
        }
    }
}
