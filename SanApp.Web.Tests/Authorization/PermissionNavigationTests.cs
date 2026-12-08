using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using SanApp.Application.Permissions;
using SanApp.Web.Components;
using SanApp.Web.Components.Layout;
using SanApp.Web.State;
using Xunit;

namespace SanApp.Web.Tests.Authorization;

public sealed class PermissionNavigationTests
{
    [Fact]
    public async Task Navigation_shows_only_entries_for_authorized_permissions()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.UsersView);

        var navigation = context.Render<NavMenu>();

        Assert.Contains("Benutzer", navigation.Markup);
        Assert.DoesNotContain("Rollen", navigation.Markup);
        Assert.DoesNotContain("Berechtigungen", navigation.Markup);
    }

    [Fact]
    public async Task Navigation_hides_all_restricted_entries_when_user_has_no_permissions()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");

        var navigation = context.Render<NavMenu>();

        Assert.DoesNotContain("Benutzer", navigation.Markup);
        Assert.DoesNotContain("Rollen", navigation.Markup);
        Assert.DoesNotContain("Berechtigungen", navigation.Markup);
    }

    [Fact]
    public async Task Direct_page_access_is_denied_without_the_required_permission()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddScoped<UserAccessState>();
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/users");

        var routes = context.Render<Routes>();

        Assert.Contains("Für diese Seite ist eine Anmeldung und die erforderliche Berechtigung notwendig.", routes.Markup);
    }
}
