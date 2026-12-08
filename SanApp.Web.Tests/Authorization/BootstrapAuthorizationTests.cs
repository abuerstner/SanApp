using System.Security.Claims;
using Cortex.Mediator;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using SanApp.Application.Permissions;
using SanApp.Domain.Users;
using SanApp.Web.Authorization;
using Xunit;

namespace SanApp.Web.Tests.Authorization;

public sealed class BootstrapAuthorizationTests
{
    [Fact]
    public async Task Bootstrap_password_change_requirement_denies_other_protected_pages()
    {
        var requirement = new BootstrapPasswordChangeRequirement();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(IdentityClaimTypes.BootstrapPasswordChangeRequired, "true")
        ],
        "Identity.Application"));
        var context = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new BootstrapPasswordChangeHandler();

        await handler.HandleAsync(context).ConfigureAwait(true);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public async Task Bootstrap_password_change_requirement_allows_user_after_password_change()
    {
        var requirement = new BootstrapPasswordChangeRequirement();
        var principal = new ClaimsPrincipal(new ClaimsIdentity("Identity.Application"));
        var context = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new BootstrapPasswordChangeHandler();

        await handler.HandleAsync(context).ConfigureAwait(true);

        Assert.True(context.HasSucceeded);
    }

    [Fact]
    public async Task Permission_policy_requires_account_status_and_completed_bootstrap_change()
    {
        var provider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(PermissionCatalog.UsersView).ConfigureAwait(true);

        Assert.NotNull(policy);
        Assert.Contains(policy.Requirements, requirement => requirement is ActiveProgramUserRequirement);
        Assert.Contains(policy.Requirements, requirement => requirement is BootstrapPasswordChangeRequirement);
        Assert.Contains(policy.Requirements, requirement =>
            requirement is PermissionRequirement permission && permission.PermissionKey == PermissionCatalog.UsersView);
    }

    [Fact]
    public async Task Active_program_user_handler_succeeds_only_when_active_account_query_succeeds()
    {
        var mediator = new Mock<IMediator>();
        mediator.SetupSequence(service => service.SendQueryAsync(
                It.IsAny<IQuery<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "Authorization.InactiveAccount",
                "Das Benutzerkonto ist nicht aktiv.",
                ResultErrorType.Forbidden)))
            .ReturnsAsync(OperationResult.Success());
        var requirement = new ActiveProgramUserRequirement();
        var principal = new ClaimsPrincipal(new ClaimsIdentity("Identity.Application"));
        var handler = new ActiveProgramUserHandler(mediator.Object);

        var inactiveContext = new AuthorizationHandlerContext([requirement], principal, null);
        await handler.HandleAsync(inactiveContext).ConfigureAwait(true);
        var activeContext = new AuthorizationHandlerContext([requirement], principal, null);
        await handler.HandleAsync(activeContext).ConfigureAwait(true);

        Assert.False(inactiveContext.HasSucceeded);
        Assert.True(activeContext.HasSucceeded);
    }
}
