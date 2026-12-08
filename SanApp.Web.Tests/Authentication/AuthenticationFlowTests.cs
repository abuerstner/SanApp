using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;
using SanApp.Web.Components.Pages.Account;
using SanApp.Web.Validation;
using Xunit;

namespace SanApp.Web.Tests.Authentication;

public sealed class AuthenticationFlowTests
{
    [Fact]
    public async Task Login_page_shows_german_fields_without_public_registration()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());

        var page = context.Render<Login>();

        Assert.Contains("Anmeldung", page.Markup);
        Assert.Contains("E-Mail-Adresse", page.Markup);
        Assert.Contains("Passwort", page.Markup);
        Assert.DoesNotContain("Registrieren", page.Markup);
        Assert.Contains(page.FindAll("label"), label => label.TextContent.Contains("E-Mail-Adresse", StringComparison.Ordinal));
        Assert.Contains(page.FindAll("label"), label => label.TextContent.Contains("Passwort", StringComparison.Ordinal));
        Assert.NotEmpty(page.FindAll("button[type=submit]"));
        Assert.All(page.FindAll("input"), input => Assert.NotEqual("-1", input.GetAttribute("tabindex")));
    }

    [Fact]
    public async Task Bootstrap_password_page_displays_the_complete_password_policy_in_german()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());

        var page = context.Render<ChangeBootstrapPassword>();

        Assert.Contains("mindestens 12 Zeichen", page.Markup);
        Assert.Contains("Großbuchstaben", page.Markup);
        Assert.Contains("Kleinbuchstaben", page.Markup);
        Assert.Contains("eine Zahl", page.Markup);
        Assert.Contains("Sonderzeichen", page.Markup);
    }
}
