using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Web.Components;
using SanApp.Web.Components.Layout;
using SanApp.Web.Components.Pages;
using SanApp.Web.Components.Pages.MedicalDevices;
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
        context.Services.AddMudServices();

        var navigation = context.Render<NavMenu>();

        Assert.Contains("Benutzerverwaltung", navigation.Markup);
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
        context.Services.AddMudServices();

        var navigation = context.Render<NavMenu>();

        Assert.Contains("Benutzerverwaltung", navigation.Markup);
        Assert.Contains("href=\"/settings\"", navigation.Markup);
        Assert.DoesNotContain("href=\"users\"", navigation.Markup);
        Assert.DoesNotContain("Rollen", navigation.Markup);
        Assert.DoesNotContain("Berechtigungen", navigation.Markup);
    }

    [Fact]
    public async Task Navigation_groups_use_native_disclosure_controls()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        context.Services.AddMudServices();

        var navigation = context.Render<NavMenu>();
        var groups = navigation.FindAll("details.navigation-group");

        Assert.Equal(3, groups.Count);
        Assert.Equal("Geräteverwaltung", groups[0].QuerySelector("summary")?.TextContent.Trim());
        Assert.Equal("Fahrzeugverwaltung", groups[1].QuerySelector("summary")?.TextContent.Trim());
        Assert.Equal("Benutzerverwaltung", groups[2].QuerySelector("summary")?.TextContent.Trim());
        Assert.All(groups, group => Assert.Null(group.GetAttribute("open")));
    }

    [Fact]
    public async Task Medical_device_navigation_separates_view_notifications_and_configuration()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesNotifications);
        context.Services.AddMudServices();

        var navigation = context.Render<NavMenu>();

        Assert.Contains("Geräteverwaltung", navigation.Markup);
        Assert.Contains("Gerätefälligkeiten", navigation.Markup);
        Assert.Contains("href=\"/settings\"", navigation.Markup);
        Assert.DoesNotContain("Medizinische Geräte", navigation.Markup);
    }

    [Fact]
    public async Task Settings_navigation_is_standalone_and_settings_sections_require_configuration_permission()
    {
        await using var permittedContext = new BunitTestContext();
        var permittedAuthorization = permittedContext.AddAuthorization();
        permittedAuthorization.SetAuthorized("Test manager");
        permittedAuthorization.SetPolicies(PermissionCatalog.MedicalDevicesConfigure);
        permittedContext.Services.AddMudServices();
        var permittedNavigation = permittedContext.Render<NavMenu>();

        Assert.Contains("Einstellungen", permittedNavigation.Markup);
        Assert.Contains("href=\"/settings\"", permittedNavigation.Markup);
        Assert.DoesNotContain("Gerätekategorien", permittedNavigation.Markup);

        await using var deniedContext = new BunitTestContext();
        var deniedAuthorization = deniedContext.AddAuthorization();
        deniedAuthorization.SetAuthorized("Test user");
        deniedAuthorization.SetPolicies(PermissionCatalog.MedicalDevicesView);
        deniedContext.Services.AddMudServices();
        var deniedNavigation = deniedContext.Render<NavMenu>();

        Assert.Contains("href=\"/settings\"", deniedNavigation.Markup);
        Assert.DoesNotContain("Gerätekategorien", deniedNavigation.Markup);
    }

    [Fact]
    public async Task Settings_navigation_is_hidden_for_anonymous_users()
    {
        await using var context = new BunitTestContext();
        context.AddAuthorization();
        context.Services.AddMudServices();

        var navigation = context.Render<NavMenu>();

        Assert.DoesNotContain("href=\"/settings\"", navigation.Markup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Notification_banner_queries_only_when_authorized(bool permitted)
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        if (permitted)
        {
            authorization.SetPolicies(PermissionCatalog.MedicalDevicesNotifications);
        }
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(
                new DueDevicesNotificationResult([new(Guid.NewGuid(), DeviceStatus.Overdue, new DateOnly(2026, 12, 11))])));
        context.Services.AddSingleton(mediator.Object);

        var banner = context.Render<MedicalDeviceNotificationBanner>();

        if (permitted)
        {
            Assert.Contains("1 überfällig", banner.Markup);
            Assert.Contains("Fälligkeiten ansehen", banner.Markup);
        }
        else
        {
            Assert.DoesNotContain("Fälligkeiten ansehen", banner.Markup);
        }
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()),
            permitted ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Notification_banner_refreshes_after_a_device_change()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesNotifications);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var notifier = new MedicalDeviceChangeNotifier();
        context.Services.AddSingleton(notifier);
        var mediator = new Mock<IMediator>();
        mediator.SetupSequence(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult([])))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult(
                [new(Guid.NewGuid(), DeviceStatus.DueSoon, new DateOnly(2026, 12, 11))])));
        context.Services.AddSingleton(mediator.Object);

        var banner = context.Render<MedicalDeviceNotificationBanner>();
        Assert.DoesNotContain("Fälligkeiten ansehen", banner.Markup);
        await banner.InvokeAsync(notifier.NotifyChanged);

        banner.WaitForAssertion(() => Assert.Contains("1 bald fällig", banner.Markup));
    }

    [Fact]
    public async Task Notification_banner_rechecks_changes_received_during_a_query()
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesNotifications);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var notifier = new MedicalDeviceChangeNotifier();
        context.Services.AddSingleton(notifier);
        var pendingQuery = new TaskCompletionSource<OperationResult<DueDevicesNotificationResult>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var mediator = new Mock<IMediator>();
        mediator.SetupSequence(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(pendingQuery.Task)
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult(
                [new(Guid.NewGuid(), DeviceStatus.Overdue, new DateOnly(2026, 12, 11))])));
        context.Services.AddSingleton(mediator.Object);

        var banner = context.Render<MedicalDeviceNotificationBanner>();
        await banner.InvokeAsync(notifier.NotifyChanged);
        pendingQuery.SetResult(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult([])));

        banner.WaitForAssertion(() => Assert.Contains("1 überfällig", banner.Markup));
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Prerendered_notification_banner_does_not_subscribe_to_long_lived_events()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var notifier = new MedicalDeviceChangeNotifier();
        services.AddSingleton(notifier);
        services.AddSingleton<NavigationManager, TestNavigationManager>();
        services.AddSingleton<AuthenticationStateProvider, TestAuthenticationStateProvider>();
        var authorization = new Mock<IAuthorizationService>();
        authorization.Setup(service => service.AuthorizeAsync(
                It.IsAny<System.Security.Claims.ClaimsPrincipal>(), It.IsAny<object?>(), It.IsAny<string>()))
            .ReturnsAsync(AuthorizationResult.Success());
        services.AddSingleton(authorization.Object);
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult([])));
        services.AddSingleton(mediator.Object);
        await using var provider = services.BuildServiceProvider();
        var requestScope = provider.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(requestScope.ServiceProvider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<MedicalDeviceNotificationBanner>());
        await requestScope.DisposeAsync();
        await renderer.Dispatcher.InvokeAsync(notifier.NotifyChanged);

        authorization.Verify(service => service.AuthorizeAsync(
            It.IsAny<System.Security.Claims.ClaimsPrincipal>(), It.IsAny<object?>(),
            PermissionCatalog.MedicalDevicesNotifications), Times.Never);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Disposing_notification_banner_cancels_its_in_flight_query()
    {
        var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesNotifications);
        context.Services.AddMudServices();
        var queryStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (IQuery<OperationResult<DueDevicesNotificationResult>> _, CancellationToken token) =>
            {
                queryStarted.TrySetResult(token);
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult([]));
            });
        context.Services.AddSingleton(mediator.Object);

        context.Render<MedicalDeviceNotificationBanner>();
        var cancellationToken = await queryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        await context.DisposeAsync();

        Assert.True(cancellationToken.IsCancellationRequested);
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/");
    }

    private sealed class TestAuthenticationStateProvider : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new System.Security.Claims.ClaimsPrincipal()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Due_overview_exposes_detail_links_only_to_users_with_view_permission(bool canView)
    {
        await using var context = new BunitTestContext();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(canView
            ? [PermissionCatalog.MedicalDevicesNotifications, PermissionCatalog.MedicalDevicesView]
            : [PermissionCatalog.MedicalDevicesNotifications]);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var id = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(new DueDevicesNotificationResult(
                [new(id, DeviceStatus.DueSoon, new DateOnly(2026, 12, 11))])));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<DueMedicalDevices>();

        Assert.Contains("Bald fällig", page.Markup);
        if (canView)
        {
            Assert.Contains($"/medical-devices/{id}", page.Markup);
        }
        else
        {
            Assert.DoesNotContain(id.ToString(), page.Markup);
            Assert.DoesNotContain("Gerät ansehen", page.Markup);
        }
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
        context.Services.AddSingleton(Mock.Of<IMediator>());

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
        context.Services.AddSingleton(Mock.Of<IMediator>());
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/users");

        var routes = context.Render<Routes>();

        Assert.Contains("Für diese Seite ist eine Anmeldung und die erforderliche Berechtigung notwendig.", routes.Markup);
    }
}
