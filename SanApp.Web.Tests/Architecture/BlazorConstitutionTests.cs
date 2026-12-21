using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Web.Components.Layout;
using SanApp.Web.State;
using Xunit;

namespace SanApp.Web.Tests.Architecture;

public sealed class BlazorConstitutionTests
{
    [Fact]
    public void Render_modes_are_component_scoped_and_every_interactive_component_is_marked()
    {
        var componentRoot = Path.Combine(AppContext.BaseDirectory, "WebComponents");
        var appSource = File.ReadAllText(Path.Combine(componentRoot, "App.razor"));
        var routesSource = File.ReadAllText(Path.Combine(componentRoot, "Routes.razor"));

        Assert.DoesNotContain("@rendermode", appSource, StringComparison.Ordinal);
        Assert.DoesNotContain("@rendermode", routesSource, StringComparison.Ordinal);

        var interactiveMarkers = new[]
        {
            "@bind", "@onclick", "@onchange", "OnValidSubmit", "OnInvalidSubmit", "OnSubmit", "OnClick=", "ValueChanged="
        };
        var interactiveComponents = Directory.GetFiles(componentRoot, "*.razor", SearchOption.AllDirectories)
            .Where(path => !StaticServerRenderedCookiePages.Contains(Path.GetFileName(path)))
            .Where(path => !DynamicallyRenderedDialogs.Contains(Path.GetFileName(path)))
            .Where(path => Path.GetFileName(path) != "DialogTitle.razor")
            .Select(path => (Path: path, Source: File.ReadAllText(path)))
            .Where(component => interactiveMarkers.Any(marker => component.Source.Contains(marker, StringComparison.Ordinal)));

        foreach (var component in interactiveComponents)
        {
            Assert.Contains("@rendermode InteractiveServer", component.Source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Dialog_providers_are_inside_interactive_pages_and_dialogs_share_the_host_render_mode()
    {
        var componentRoot = Path.Combine(AppContext.BaseDirectory, "WebComponents");

        foreach (var (directory, fileName) in new[]
                 {
                     ("MedicalDevices", "MedicalDevices.razor"),
                     ("Vehicles", "Vehicles.razor"),
                     ("Vehicles", "DueVehicles.razor"),
                     ("Roles", "Roles.razor")
                 })
        {
            var source = File.ReadAllText(Path.Combine(componentRoot, "Pages", directory, fileName));

            Assert.Contains("@rendermode InteractiveServer", source, StringComparison.Ordinal);
            Assert.Contains("<MudDialogProvider", source, StringComparison.Ordinal);
        }

        foreach (var fileName in DynamicallyRenderedDialogs)
        {
            var directory = fileName == "CreateRoleDialog.razor"
                ? "Roles"
                : fileName.StartsWith("Vehicle", StringComparison.Ordinal) ? "Vehicles" : "MedicalDevices";
            var source = File.ReadAllText(Path.Combine(componentRoot, "Pages", directory, fileName));

            Assert.DoesNotContain("@rendermode", source, StringComparison.Ordinal);
            Assert.Contains("<DialogTitle Title=", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Pages_that_write_authentication_cookies_are_static_server_rendered()
    {
        var componentRoot = Path.Combine(AppContext.BaseDirectory, "WebComponents", "Pages", "Account");

        foreach (var fileName in StaticServerRenderedCookiePages)
        {
            var source = File.ReadAllText(Path.Combine(componentRoot, fileName));

            Assert.DoesNotContain("@rendermode", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Static_form_models_use_the_rendered_form_field_prefix()
    {
        var componentRoot = Path.Combine(AppContext.BaseDirectory, "WebComponents", "Pages", "Account");

        foreach (var fileName in new[] { "Login.razor", "ChangeBootstrapPassword.razor" })
        {
            var source = File.ReadAllText(Path.Combine(componentRoot, fileName));

            Assert.Contains("[SupplyParameterFromForm(Name = nameof(Form))]", source, StringComparison.Ordinal);
        }
    }

    // Sign-in, sign-out and password change set or delete the auth cookie, which is only possible
    // while the HTTP response has not started. Interactive circuits cannot do that.
    private static readonly string[] StaticServerRenderedCookiePages =
    [
        "Login.razor",
        "ChangeBootstrapPassword.razor",
        "Authentication.razor"
    ];

    private static readonly string[] DynamicallyRenderedDialogs =
    [
        "MedicalDeviceCreateDialog.razor",
        "MedicalDeviceDetailsDialog.razor",
        "MedicalDeviceEditDialog.razor",
        "MedicalDeviceInspectionDialog.razor",
        "VehicleDetailsDialog.razor",
        "VehicleEditDialog.razor",
        "VehicleMaintenanceDialog.razor",
        "VehicleTripDialog.razor",
        "VehicleDeviceAssignmentDialog.razor",
        "CreateRoleDialog.razor"
    ];

    [Fact]
    public void Navigation_receives_user_access_state_through_a_cascading_parameter()
    {
        var stateProperty = typeof(NavMenu).GetProperty("UserAccessState", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(stateProperty);
        Assert.NotNull(stateProperty.GetCustomAttribute<CascadingParameterAttribute>());
    }

    [Fact]
    public void User_access_state_is_isolated_per_dependency_injection_scope()
    {
        using var provider = new ServiceCollection()
            .AddScoped<UserAccessState>()
            .BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var firstState = firstScope.ServiceProvider.GetRequiredService<UserAccessState>();
        var secondState = secondScope.ServiceProvider.GetRequiredService<UserAccessState>();
        var selectedUserId = Guid.NewGuid();

        firstState.SelectProgramUser(selectedUserId);

        Assert.Equal(selectedUserId, firstState.SelectedProgramUserId);
        Assert.Null(secondState.SelectedProgramUserId);
    }
}
