using System.Reflection;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Microsoft.AspNetCore.Components;
using MudBlazor.Services;
using SanApp.Web.Components.Pages;
using Xunit;

namespace SanApp.Web.Tests.State;

public sealed class PersistentComponentStateTests
{
    [Fact]
    public async Task Overview_initializes_a_non_secret_date_when_no_persisted_state_is_available()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization();
        context.Services.AddMudServices();

        var overview = context.Render<Home>();

        Assert.Equal(DateTime.Today, overview.Instance.SelectedDate);
        await Task.CompletedTask.ConfigureAwait(true);
    }

    [Fact]
    public void Overview_persists_only_the_non_secret_date_state()
    {
        var persistedProperties = typeof(Home)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(property => property.GetCustomAttribute<PersistentStateAttribute>() is not null)
            .Select(property => property.Name);

        Assert.Equal([nameof(Home.SelectedDate)], persistedProperties);
    }
}
