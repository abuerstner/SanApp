using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using SanApp.Application.Permissions;
using SanApp.Web.Components;
using SanApp.Web.Components.Layout;
using SanApp.Web.Components.Pages;
using SanApp.Web.State;
using Xunit;

namespace SanApp.Web.Tests.Authorization;

public sealed class PermissionNavigationTests
{
    [Fact]
    public async Task Overview_shows_only_quick_links_for_authorized_permissions()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.UsersView, PermissionCatalog.PermissionsView);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();

        var overview = context.Render<Home>();

        Assert.Contains("Benutzerverwaltung", overview.Markup);
        Assert.Contains("Berechtigungskatalog", overview.Markup);
        Assert.DoesNotContain("Rollenverwaltung", overview.Markup);
    }

    [Fact]
    public async Task Overview_hides_restricted_quick_links_without_permissions()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();

        var overview = context.Render<Home>();

        Assert.DoesNotContain("Benutzerverwaltung", overview.Markup);
        Assert.DoesNotContain("Rollenverwaltung", overview.Markup);
        Assert.DoesNotContain("Berechtigungskatalog", overview.Markup);
    }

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
    public async Task Main_layout_places_navigation_beside_page_content_with_mobile_toggle()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddScoped<UserAccessState>();

        var layout = context.Render<MainLayout>(parameters => parameters
            .Add(component => component.Body, builder => builder.AddContent(0, "Layout content")));

        Assert.Contains("<aside id=\"app-sidebar\"", layout.Markup);
        Assert.Contains("aria-label=\"Hauptnavigation\"", layout.Markup);
        Assert.Contains("<label for=\"navigation-toggle\"", layout.Markup);
        Assert.Contains("Layout content", layout.Markup);
        Assert.Contains("Sanitätsdienstverwaltung", layout.Markup);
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
