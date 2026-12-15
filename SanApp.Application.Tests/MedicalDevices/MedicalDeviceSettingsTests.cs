using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Tests.MedicalDevices;

public sealed class MedicalDeviceSettingsTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    [Fact]
    public async Task Settings_update_requires_configure_permission_and_resynchronizes_statuses()
    {
        var settings = MedicalDeviceSettings.CreateDefault();
        var repository = CreateSettingsRepository(settings);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesConfigure);
        var synchronizer = CreateStatusSynchronizer();
        var handler = new UpdateMedicalDeviceWarningSettingsCommandHandler(
            authorization.Object, repository.Object, CreateUnitOfWork(), synchronizer.Object);

        var result = await handler.Handle(
            new UpdateMedicalDeviceWarningSettingsCommand(3, 6), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, settings.WarningMonths);
        Assert.Equal(6, settings.DefaultInspectionIntervalMonths);
        Assert.Equal(new MedicalDeviceWarningSettingsResult(3, 6), result.Value);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()), Times.Once);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Settings_update_is_rejected_without_configure_permission()
    {
        var settings = MedicalDeviceSettings.CreateDefault();
        var repository = CreateSettingsRepository(settings);
        var authorization = CreateDeniedAuthorization(PermissionCatalog.MedicalDevicesConfigure);
        var synchronizer = CreateStatusSynchronizer();
        var handler = new UpdateMedicalDeviceWarningSettingsCommandHandler(
            authorization.Object, repository.Object, CreateUnitOfWork(), synchronizer.Object);

        var result = await handler.Handle(
            new UpdateMedicalDeviceWarningSettingsCommand(3, 6), CancellationToken.None);

        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        Assert.Equal(2, settings.WarningMonths);
        Assert.Equal(12, settings.DefaultInspectionIntervalMonths);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Settings_validator_rejects_negative_warning_period_and_nonpositive_default_interval()
    {
        var validator = new UpdateMedicalDeviceWarningSettingsCommandValidator();

        Assert.False(validator.Validate(new UpdateMedicalDeviceWarningSettingsCommand(-1, 12)).IsValid);
        Assert.False(validator.Validate(new UpdateMedicalDeviceWarningSettingsCommand(2, 0)).IsValid);
    }

    [Fact]
    public async Task Warning_settings_query_requires_configure_permission()
    {
        var repository = CreateSettingsRepository(MedicalDeviceSettings.CreateDefault());
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesConfigure);
        var handler = new GetMedicalDeviceWarningSettingsQueryHandler(
            authorization.Object, repository.Object, CreateUnitOfWork(), CreateStatusSynchronizer().Object);

        var result = await handler.Handle(new GetMedicalDeviceWarningSettingsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new MedicalDeviceWarningSettingsResult(2, 12), result.Value);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Creation_defaults_query_uses_manage_permission_without_requiring_configure()
    {
        var repository = CreateSettingsRepository(MedicalDeviceSettings.CreateDefault());
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesManage);
        var handler = new GetMedicalDeviceCreationDefaultsQueryHandler(
            authorization.Object, repository.Object, CreateUnitOfWork(), CreateStatusSynchronizer().Object);

        var result = await handler.Handle(new GetMedicalDeviceCreationDefaultsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(12, Assert.IsType<MedicalDeviceCreationDefaultsResult>(result.Value).InspectionIntervalMonths);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Due_or_overdue_specification_excludes_locked_and_decommissioned_devices()
    {
        var dueSoon = CreateDevice("MED-DUE", Today.AddDays(20));
        var overdue = CreateDevice("MED-OVERDUE", Today);
        var defective = CreateDevice("MED-DEFECTIVE", Today.AddDays(20));
        var decommissioned = CreateDevice("MED-RETIRED", Today.AddDays(20));
        Assert.True(defective.Lock(Today, 2));
        Assert.True(decommissioned.Decommission(Today, 2));
        var criteria = new DueOrOverdueMedicalDevicesSpecification().Criteria!.Compile();

        Assert.True(criteria(dueSoon));
        Assert.True(criteria(overdue));
        Assert.False(criteria(defective));
        Assert.False(criteria(decommissioned));
    }

    [Fact]
    public async Task Due_devices_query_requires_notifications_permission_and_returns_only_current_due_statuses()
    {
        var dueSoon = CreateDevice("MED-DUE", Today.AddDays(20));
        var overdue = CreateDevice("MED-OVERDUE", Today);
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<MedicalDevice>)[dueSoon, overdue]);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesNotifications);
        var synchronizer = CreateStatusSynchronizer();
        var handler = new GetDueAndOverdueMedicalDevicesQueryHandler(
            authorization.Object, devices.Object, CreateUnitOfWork(), synchronizer.Object);

        var result = await handler.Handle(new GetDueAndOverdueMedicalDevicesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dueResult = Assert.IsType<DueDevicesNotificationResult>(result.Value);
        Assert.Equal(1, dueResult.DueSoonCount);
        Assert.Equal(1, dueResult.OverdueCount);
        Assert.Equal(2, dueResult.Devices.Count);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesNotifications, It.IsAny<CancellationToken>()), Times.Once);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<IRepository<MedicalDeviceSettings>> CreateSettingsRepository(MedicalDeviceSettings settings)
    {
        var repository = new Mock<IRepository<MedicalDeviceSettings>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceSettings>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(settings);
        return repository;
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(permission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<ICurrentUserAuthorization> CreateDeniedAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(permission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "Authorization.PermissionDenied",
                "Für diese Aktion fehlt die erforderliche Berechtigung.",
                ResultErrorType.Forbidden)));
        return authorization;
    }

    private static IUnitOfWork CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork.Object;
    }

    private static Mock<IMedicalDeviceStatusSynchronizer> CreateStatusSynchronizer()
    {
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return synchronizer;
    }

    private static MedicalDevice CreateDevice(string inventoryNumber, DateOnly dueDate)
    {
        Assert.True(InventoryNumber.TryCreate(inventoryNumber, out var number));
        Assert.True(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Lager", null, out var location));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(), number, "SER-001", "Hersteller", "Modell", CreateCategory(),
            new DateOnly(2024, 1, 1), location, new InspectionInterval(12), dueDate, Today, 2, out var device));
        return Assert.IsType<MedicalDevice>(device);
    }

    private static MedicalDeviceCategory CreateCategory()
    {
        Assert.True(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), "Kategorie", out var category));
        return category!;
    }
}