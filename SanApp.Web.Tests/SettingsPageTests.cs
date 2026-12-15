using System.Reflection;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using SanApp.Application.Permissions;
using SanApp.Web.Components.Pages;
using Xunit;

namespace SanApp.Web.Tests;

public sealed class SettingsPageTests
{
    [Fact]
    public async Task Settings_page_is_available_to_signed_in_users_without_settings_permissions()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        context.Services.AddMudServices();

        var page = context.Render<Settings>();

        Assert.Contains("Einstellungen", page.Markup);
        Assert.Contains("Für Ihr Konto sind derzeit keine Einstellungsbereiche freigeschaltet.", page.Markup);
        Assert.DoesNotContain("Medizinische Geräte", page.Markup);
        Assert.DoesNotContain("Prüfintervalle", page.Markup);
        Assert.DoesNotContain("Kategorien", page.Markup);
    }

    [Fact]
    public async Task Settings_page_shows_sections_when_user_has_the_matching_permission()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesConfigure);
        context.Services.AddMudServices();

        var page = context.Render<Settings>();

        Assert.Contains("Medizinische Geräte", page.Markup);
        Assert.Contains("Prüfintervalle", page.Markup);
        Assert.Contains("Kategorien", page.Markup);
        Assert.Contains("Wählen Sie links einen Einstellungsbereich aus.", page.Markup);
    }

    [Fact]
    public void Settings_route_requires_authentication_but_no_feature_permission()
    {
        var type = typeof(Settings);
        var authorization = Assert.Single(type.GetCustomAttributes<AuthorizeAttribute>());

        Assert.Null(authorization.Policy);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/settings");
    }
}