using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SanApp.Application.Identity;

namespace SanApp.Web.Authorization;

public sealed class IdentityRevalidatingAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    IServiceScopeFactory serviceScopeFactory,
    IOptions<IdentityOptions> identityOptions)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(2);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        var principal = authenticationState.User;
        var identityUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(identityUserId, out var parsedIdentityUserId))
        {
            return false;
        }

        var securityStampClaimType = identityOptions.Value.ClaimsIdentity.SecurityStampClaimType;
        var securityStamp = principal.FindFirstValue(securityStampClaimType);
        var mustChangeBootstrapPassword = principal.HasClaim(
            IdentityClaimTypes.BootstrapPasswordChangeRequired,
            "true");

        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var sessionValidator = scope.ServiceProvider.GetRequiredService<IIdentitySessionValidator>();
        return await sessionValidator.IsValidAsync(
                parsedIdentityUserId,
                securityStamp,
                mustChangeBootstrapPassword,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
