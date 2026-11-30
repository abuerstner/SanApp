using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using SanApp.Components.Layout;

namespace SanApp.Client.Tests.Layout;

public sealed class MainLayoutTests
{
    [Fact]
    public async Task LayoutProvidesSharedMudProvidersAndAccessiblePageLandmarks()
    {
        await using var context = new BunitContext();
        ConfigureServices(context, "Helfer");
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = context.Render<MainLayout>(parameters => parameters.Add(
            layout => layout.Body,
            (RenderFragment)(builder => builder.AddMarkupContent(0, "<h1 id=\"test-heading\">Testseite</h1>"))));

        Assert.Contains("Testseite", cut.Markup);
        Assert.Contains(cut.FindAll("main"), main => main.GetAttribute("aria-label") == "Hauptinhalt");
        Assert.Contains(cut.FindAll("aside"), aside => aside.GetAttribute("aria-label") == "Hauptnavigation");
        Assert.Equal("Reload", cut.Find("#blazor-error-ui a.reload").TextContent);
        Assert.Single(cut.FindComponents<MudThemeProvider>());
        Assert.Single(cut.FindComponents<MudPopoverProvider>());
        Assert.Single(cut.FindComponents<MudDialogProvider>());
        Assert.Single(cut.FindComponents<MudSnackbarProvider>());
    }

    [Fact]
    public async Task LayoutDoesNotExposeRoleLinksBeforeAuthenticationResolves()
    {
        await using var context = new BunitContext();
        var authenticationState = new TaskCompletionSource<AuthenticationState>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Services.AddMudServices();
        context.Services.AddAuthorizationCore();
        context.Services.AddSingleton<IAuthorizationService, TestAuthorizationService>();
        context.Services.AddSingleton<AuthenticationStateProvider>(new DelayedAuthenticationStateProvider(authenticationState.Task));
        context.Services.AddCascadingAuthenticationState();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = context.Render<MainLayout>(parameters => parameters.Add(
            layout => layout.Body,
            (RenderFragment)(builder => builder.AddMarkupContent(0, "<h1>Testseite</h1>"))));

        Assert.DoesNotContain(cut.FindAll("a"), link => link.TextContent.Contains("Benutzerverwaltung", StringComparison.Ordinal));
        authenticationState.SetResult(new AuthenticationState(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, "Administrator")], "test"))));
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("a"), link =>
            link.TextContent.Contains("Benutzerverwaltung", StringComparison.Ordinal)));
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

    private sealed class DelayedAuthenticationStateProvider(Task<AuthenticationState> authenticationState) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => authenticationState;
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
