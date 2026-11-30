using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using SanApp.Components.Layout;

namespace SanApp.Client.Tests.Layout;

public sealed class NavigationTests
{
    [Fact]
    public async Task AdministratorSeesAuthorizedRoutesAndNonInteractivePlaceholders()
    {
        await using var context = new BunitContext();
        ConfigureServices(context, "Administrator");

        var cut = context.Render<NavMenu>();

        Assert.Contains(cut.FindAll("a"), link => link.TextContent.Contains("Veranstaltungen", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("a"), link => link.TextContent.Contains("Benutzerverwaltung", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("span[aria-disabled='true']"), item => item.TextContent.Contains("Personalverwaltung", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("span[aria-disabled='true']"), item => item.TextContent.Contains("Material- und Fahrzeugverwaltung", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("span[aria-disabled='true']"), item => item.TextContent.Contains("Bedarfsplanung", StringComparison.Ordinal));
        Assert.DoesNotContain(cut.FindAll("a"), link => link.TextContent.Contains("nicht verfügbar", StringComparison.Ordinal));
        Assert.Equal("checkbox", cut.Find("input[type=checkbox]").GetAttribute("type"));
        Assert.Equal("Navigation menu", cut.Find("input[type=checkbox]").GetAttribute("title"));
    }

    [Fact]
    public async Task HelperSeesEventRouteButNotAdministrationAndPlaceholdersAreNotLinks()
    {
        await using var context = new BunitContext();
        ConfigureServices(context, "Helfer");
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/veranstaltungen");

        var cut = context.Render<NavMenu>();

        Assert.Contains(cut.FindAll("a"), link => link.TextContent.Contains("Veranstaltungen", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("a"), link => link.TextContent.Contains("Veranstaltungen", StringComparison.Ordinal)
            && link.GetAttribute("aria-current") == "page");
        Assert.DoesNotContain(cut.FindAll("a"), link => link.TextContent.Contains("Benutzerverwaltung", StringComparison.Ordinal));
        Assert.DoesNotContain(cut.FindAll("a"), link => link.TextContent.Contains("Personalverwaltung", StringComparison.Ordinal));
        Assert.Equal(3, cut.FindAll("[aria-disabled='true']").Count);
    }

    private static void ConfigureServices(BunitContext context, params string[] roles)
    {
        var claims = roles.Select(role => new Claim(ClaimTypes.Role, role));
        context.Services.AddMudServices();
        context.Services.AddAuthorizationCore();
        context.Services.AddSingleton<IAuthorizationService, TestAuthorizationService>();
        context.Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(claims));
        context.Services.AddCascadingAuthenticationState();
    }

    private sealed class TestAuthenticationStateProvider(IEnumerable<Claim> claims) : AuthenticationStateProvider
    {
        private readonly ClaimsPrincipal principal = new(new ClaimsIdentity(claims, "test"));

        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(principal));
    }

    private sealed class TestAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
        {
            var authorized = requirements.OfType<RolesAuthorizationRequirement>()
                .All(requirement => requirement.AllowedRoles.Any(user.IsInRole));
            return Task.FromResult(authorized ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        }

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(AuthorizationResult.Failed());
    }
}
