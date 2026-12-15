using Bunit;
using BunitTestContext = Bunit.BunitContext;
using MudBlazor.Services;
using SanApp.Web.Components.Pages;
using Xunit;

namespace SanApp.Web.Tests.State;

public sealed class HomeOverviewTests
{
    [Fact]
    public async Task Overview_displays_welcome_and_quick_access_sections()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization();
        context.Services.AddMudServices();

        var overview = context.Render<Home>();

        Assert.Contains("Sanitätsdienst im Blick", overview.Markup);
        Assert.Contains("Schnellzugriff", overview.Markup);
    }
}
