using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Queries;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;
using SanApp.Web.Components.Pages;
using Xunit;

namespace SanApp.Web.Tests.Pages;

public sealed class HomeDueNotificationsTests
{
    [Fact]
    public async Task Overview_shows_due_lists_for_each_notification_permission()
    {
        await using var context = CreateContext(
            PermissionCatalog.MedicalDevicesNotifications,
            PermissionCatalog.VehiclesNotifications);
        var medicalDeviceId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var mediator = CreateMediator(
            new DueDevicesNotificationResult([new(medicalDeviceId, DeviceStatus.DueSoon, new DateOnly(2026, 12, 21))]),
            new DueVehiclesNotificationResult([new(vehicleId, "B-1000", "RTW 1", VehicleStatus.Operational,
                new DateOnly(2027, 1, 15), new DateOnly(2026, 12, 28), false)]));
        context.Services.AddSingleton(mediator.Object);

        var overview = context.Render<Home>();

        Assert.Contains("Gerätefälligkeiten", overview.Markup);
        Assert.Contains("Fahrzeugfälligkeiten", overview.Markup);
        Assert.Contains("21.12.2026", overview.Markup);
        Assert.Contains("B-1000", overview.Markup);
        Assert.Contains("RTW 1", overview.Markup);
        Assert.Contains("15.01.2027", overview.Markup);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Overview_shows_and_loads_only_lists_with_the_matching_permission()
    {
        await using var context = CreateContext(PermissionCatalog.MedicalDevicesNotifications);
        var mediator = CreateMediator(
            new DueDevicesNotificationResult([new(Guid.NewGuid(), DeviceStatus.Overdue, new DateOnly(2026, 12, 1))]),
            new DueVehiclesNotificationResult([new(Guid.NewGuid(), "B-2000", "RTW 2", VehicleStatus.Locked,
                new DateOnly(2026, 11, 1), null, true)]));
        context.Services.AddSingleton(mediator.Object);

        var overview = context.Render<Home>();

        Assert.Contains("Gerätefälligkeiten", overview.Markup);
        Assert.DoesNotContain("Fahrzeugfälligkeiten", overview.Markup);
        Assert.DoesNotContain("B-2000", overview.Markup);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Overview_does_not_load_or_show_due_lists_without_notification_permissions()
    {
        await using var context = CreateContext();
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);

        var overview = context.Render<Home>();

        Assert.DoesNotContain("Gerätefälligkeiten", overview.Markup);
        Assert.DoesNotContain("Fahrzeugfälligkeiten", overview.Markup);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static BunitTestContext CreateContext(params string[] permissions)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(permissions);
        return context;
    }

    private static Mock<IMediator> CreateMediator(
        DueDevicesNotificationResult? devices = null,
        DueVehiclesNotificationResult? vehicles = null)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueDevicesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueDevicesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueDevicesNotificationResult>.Success(
                devices ?? new DueDevicesNotificationResult([])));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueVehiclesNotificationResult>.Success(
                vehicles ?? new DueVehiclesNotificationResult([])));
        return mediator;
    }
}