using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Tests.Vehicles;

public sealed class VehicleManagementTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Fact]
    public async Task Create_stores_a_valid_custom_image_and_reports_the_protected_image_url()
    {
        var type = VehicleType.CreateDefaultTypes().First();
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.AddAsync(It.IsAny<Vehicle>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var handler = new CreateVehicleCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesManage).Object,
            vehicles.Object,
            CreateTypeRepository(type).Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());
        var imageData = new byte[] { 0xff, 0xd8, 0xff };

        var result = await handler.Handle(CreateCommand(type.Id.Value) with
        {
            ImageData = imageData,
            ImageContentType = "image/jpeg",
            CurrentMileage = 12_345
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        var savedVehicle = Assert.IsType<Vehicle>(Assert.Single(
            vehicles.Invocations, invocation => invocation.Method.Name == nameof(IRepository<Vehicle>.AddAsync)).Arguments[0]);
        Assert.Equal(imageData, savedVehicle.ImageData);
        Assert.Equal(12_345, savedVehicle.CurrentMileage);
        Assert.Equal(12_345, result.Value.CurrentMileage);
        Assert.Equal($"/vehicle-images/{result.Value.Id:D}", result.Value.ImageUrl);
        Assert.True(result.Value.HasCustomImage);
    }

    [Fact]
    public void Vehicle_result_uses_the_type_image_when_no_individual_image_exists()
    {
        var vehicle = CreateVehicle(VehicleType.CreateDefaultTypes().First(), "B-1000");

        var result = VehicleResult.From(vehicle);

        Assert.False(result.HasCustomImage);
        Assert.Equal("/pictures/RTW.jpeg", result.ImageUrl);
    }

    [Fact]
    public void Vehicle_result_uses_the_uploaded_vehicle_type_image_when_no_individual_image_exists()
    {
        var type = VehicleType.CreateDefaultTypes().First();
        Assert.True(type.TrySetImage([0xff, 0xd8, 0xff], "image/jpeg"));
        var vehicle = CreateVehicle(type, "B-1000");

        var result = VehicleResult.From(vehicle);

        Assert.False(result.HasCustomImage);
        Assert.Equal($"/vehicle-type-images/{type.Id.Value:D}", result.ImageUrl);
    }

    [Fact]
    public async Task Get_vehicle_image_requires_view_permission_and_returns_the_stored_image()
    {
        var type = VehicleType.CreateDefaultTypes().First();
        var vehicle = CreateVehicle(type, "B-1000");
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        Assert.True(vehicle.TrySetImage(imageData, "image/jpeg"));
        var handler = new GetVehicleImageQueryHandler(
            CreateAuthorization(PermissionCatalog.VehiclesView).Object,
            CreateVehicleRepository(vehicle).Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new GetVehicleImageQuery(vehicle.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(imageData, result.Value.Content);
        Assert.Equal("image/jpeg", result.Value.ContentType);
    }

    [Fact]
    public async Task Record_trip_requires_manage_permission_and_updates_vehicle_history()
    {
        var type = VehicleType.CreateDefaultTypes().First();
        var vehicle = CreateVehicle(type, "B-1000");
        var handler = new RecordVehicleTripCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesManage).Object,
            CreateVehicleRepository(vehicle).Object,
            CreateUnitOfWork().Object,
            CreateVehicleSynchronizer());
        var command = new RecordVehicleTripCommand(
            vehicle.Id.Value,
            new DateTime(2026, 12, 15, 8, 0, 0),
            new DateTime(2026, 12, 15, 9, 0, 0),
            0,
            10_100,
            "Max Mustermann",
            "Patiententransport");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(0, result.Value.StartMileage);
        Assert.Equal(10_100, result.Value.Distance);
        Assert.Equal("Max Mustermann", result.Value.Driver);
        Assert.Single(vehicle.TripRecords);
        Assert.Equal(10_100, vehicle.CurrentMileage);
    }

    [Fact]
    public async Task Record_trip_is_forbidden_without_vehicle_manage_permission()
    {
        var vehicle = CreateVehicle(VehicleType.CreateDefaultTypes().First(), "B-1000");
        var handler = new RecordVehicleTripCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesView).Object,
            CreateVehicleRepository(vehicle).Object,
            CreateUnitOfWork().Object,
            CreateVehicleSynchronizer());

        var result = await handler.Handle(new RecordVehicleTripCommand(
            vehicle.Id.Value,
            new DateTime(2026, 12, 15, 8, 0, 0),
            new DateTime(2026, 12, 15, 9, 0, 0),
            0,
            10_100,
            "Max Mustermann",
            "Patiententransport"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Empty(vehicle.TripRecords);
        Assert.Equal(0, vehicle.CurrentMileage);
    }

    [Fact]
    public async Task Create_requires_manage_permission_and_does_not_add_vehicle_when_forbidden()
    {
        var type = CreateVehicleType();
        var types = CreateTypeRepository(type);
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.AddAsync(It.IsAny<Vehicle>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var authorization = CreateAuthorization(PermissionCatalog.VehiclesView);
        var handler = new CreateVehicleCommandHandler(
            authorization.Object,
            vehicles.Object,
            types.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());

        var result = await handler.Handle(CreateCommand(type.Id.Value), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        vehicles.Verify(repository => repository.AddAsync(It.IsAny<Vehicle>(), It.IsAny<CancellationToken>()), Times.Never);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.VehiclesManage, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_rejects_duplicate_whitespace_normalized_license_plates()
    {
        var type = CreateVehicleType();
        var existingVehicle = CreateVehicle(type, "B-1234");
        var vehicles = CreateVehicleRepository(existingVehicle);
        var handler = new CreateVehicleCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesManage).Object,
            vehicles.Object,
            CreateTypeRepository(type).Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());

        var result = await handler.Handle(CreateCommand(type.Id.Value) with { LicensePlate = "b - 1234" }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Vehicles.LicensePlateAlreadyExists");
        vehicles.Verify(repository => repository.AddAsync(It.IsAny<Vehicle>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Maintenance_requires_maintain_permission_and_updates_due_date_and_status()
    {
        var type = CreateVehicleType();
        var vehicle = CreateVehicle(type, "B-1234", nextMaintenanceDueDate: Today.AddDays(-1));
        var vehicles = CreateVehicleRepository(vehicle);
        var handler = new RecordVehicleMaintenanceCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesMaintain).Object,
            vehicles.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());
        var command = new RecordVehicleMaintenanceCommand(
            vehicle.Id.Value,
            VehicleMaintenanceType.Maintenance,
            Today,
            "Werkstatt",
            "Wartung abgeschlossen",
            Today.AddMonths(6));

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Today.AddMonths(6), vehicle.NextMaintenanceDueDate);
        Assert.Equal(VehicleStatus.Operational, vehicle.Status);
        Assert.Single(vehicle.MaintenanceRecords);
    }

    [Fact]
    public async Task Device_assignment_and_unassignment_keep_the_vehicle_reference_consistent()
    {
        var type = CreateVehicleType();
        var vehicle = CreateVehicle(type, "B-1234");
        var device = CreateDevice();
        var vehicleRepository = CreateVehicleRepository(vehicle);
        var deviceRepository = CreateDeviceRepository(device);
        var settingsRepository = CreateDeviceSettingsRepository();
        var authorization = CreateAuthorization(PermissionCatalog.VehiclesManage).Object;
        var unitOfWork = CreateUnitOfWork().Object;
        var vehicleSynchronizer = CreateVehicleSynchronizer();
        var deviceSynchronizer = CreateDeviceSynchronizer();
        var clock = CreateClock();
        var assignHandler = new AssignMedicalDeviceToVehicleCommandHandler(
            authorization,
            vehicleRepository.Object,
            deviceRepository.Object,
            settingsRepository.Object,
            unitOfWork,
            vehicleSynchronizer,
            deviceSynchronizer,
            clock);
        var unassignHandler = new UnassignMedicalDeviceFromVehicleCommandHandler(
            authorization,
            vehicleRepository.Object,
            deviceRepository.Object,
            settingsRepository.Object,
            unitOfWork,
            vehicleSynchronizer,
            deviceSynchronizer,
            clock);

        var assigned = await assignHandler.Handle(
            new AssignMedicalDeviceToVehicleCommand(vehicle.Id.Value, device.Id.Value), CancellationToken.None);
        Assert.True(assigned.IsSuccess);
        Assert.Equal(DeviceAssignmentType.Vehicle, device.LocationOrAssignment.Type);
        Assert.Equal($"{vehicle.RadioCallSign} – {vehicle.LicensePlate}", device.LocationOrAssignment.Label);
        Assert.Equal(vehicle.Id.Value.ToString("D"), device.LocationOrAssignment.Reference);

        var unassigned = await unassignHandler.Handle(
            new UnassignMedicalDeviceFromVehicleCommand(vehicle.Id.Value, device.Id.Value), CancellationToken.None);
        Assert.True(unassigned.IsSuccess);
        Assert.Equal(DeviceAssignmentType.FreeText, device.LocationOrAssignment.Type);
        Assert.Null(device.LocationOrAssignment.Reference);
    }

    [Fact]
    public async Task Decommission_is_blocked_until_all_devices_are_unassigned()
    {
        var type = CreateVehicleType();
        var vehicle = CreateVehicle(type, "B-1234");
        var vehicleRepository = CreateVehicleRepository(vehicle);
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.CountAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var handler = new DecommissionVehicleCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesManage).Object,
            vehicleRepository.Object,
            devices.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());

        var result = await handler.Handle(
            new DecommissionVehicleCommand(vehicle.Id.Value, "Ersetzt"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Vehicles.DevicesStillAssigned");
        Assert.False(vehicle.IsDecommissioned);
    }

    [Fact]
    public async Task Vehicle_detail_query_projects_devices_from_their_location_assignment()
    {
        var type = CreateVehicleType();
        var vehicle = CreateVehicle(type, "B-1234");
        var device = CreateDevice();
        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.Vehicle, "B-1234 – Rufname", vehicle.Id.Value.ToString("D"), out var assignment));
        Assert.True(device.TryUpdateLocationAssignment(assignment, Today, warningMonths: 2));
        var handler = new GetVehicleByIdQueryHandler(
            CreateAuthorization(PermissionCatalog.VehiclesView).Object,
            CreateVehicleRepository(vehicle).Object,
            CreateDeviceRepository(device).Object,
            CreateUnitOfWork().Object,
            CreateVehicleSynchronizer());

        var result = await handler.Handle(new GetVehicleByIdQuery(vehicle.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(vehicle.Id.Value, result.Value!.Vehicle.Id);
        var assignedDevice = Assert.Single(result.Value.MedicalDevices);
        Assert.Equal(device.Id.Value, assignedDevice.Id);
        Assert.Equal(vehicle.Id.Value.ToString("D"), assignedDevice.LocationReference);
    }

    [Fact]
    public async Task Due_query_counts_warning_and_overdue_vehicles_using_central_settings()
    {
        var type = CreateVehicleType();
        var dueSoon = CreateVehicle(type, "B-1234", nextTechnicalInspectionDueDate: Today.AddMonths(1));
        var overdue = CreateVehicle(type, "B-2345", nextTechnicalInspectionDueDate: Today.AddDays(-1));
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([dueSoon, overdue]);
        var handler = new GetDueOrOverdueVehiclesQueryHandler(
            CreateAuthorization(PermissionCatalog.VehiclesNotifications).Object,
            vehicles.Object,
            CreateVehicleSettingsRepository(VehicleSettings.CreateDefault()).Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateVehicleSynchronizer());

        var result = await handler.Handle(new GetDueOrOverdueVehiclesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.DueSoonCount);
        Assert.Equal(1, result.Value.OverdueCount);
        Assert.Contains(result.Value.Vehicles, vehicle => vehicle.Id == dueSoon.Id.Value && !vehicle.IsOverdue);
        Assert.Contains(result.Value.Vehicles, vehicle => vehicle.Id == overdue.Id.Value && vehicle.IsOverdue);
    }

    [Fact]
    public async Task Due_query_is_forbidden_without_notification_permission()
    {
        var vehicles = new Mock<IRepository<Vehicle>>();
        var settings = CreateVehicleSettingsRepository(VehicleSettings.CreateDefault());
        var synchronizer = new Mock<IVehicleStatusSynchronizer>();
        var handler = new GetDueOrOverdueVehiclesQueryHandler(
            CreateAuthorization(PermissionCatalog.VehiclesView).Object,
            vehicles.Object,
            settings.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            synchronizer.Object);

        var result = await handler.Handle(new GetDueOrOverdueVehiclesQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        vehicles.Verify(repository => repository.ListAsync(
            It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()), Times.Never);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Warning_period_updates_immediately_with_configure_permission()
    {
        var settings = VehicleSettings.CreateDefault();
        var settingsRepository = CreateVehicleSettingsRepository(settings);
        var handler = new UpdateVehicleWarningSettingsCommandHandler(
            CreateAuthorization(PermissionCatalog.VehiclesConfigure).Object,
            settingsRepository.Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new UpdateVehicleWarningSettingsCommand(5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value!.WarningMonths);
        Assert.Equal(5, settings.WarningMonths);
    }

    [Fact]
    public void Due_specification_excludes_decommissioned_vehicles_and_includes_warning_window()
    {
        var type = CreateVehicleType();
        var dueSoon = CreateVehicle(type, "B-1234", nextTechnicalInspectionDueDate: Today.AddMonths(2));
        var notDue = CreateVehicle(type, "B-2345", nextTechnicalInspectionDueDate: Today.AddMonths(3));
        var decommissioned = CreateVehicle(type, "B-3456", nextTechnicalInspectionDueDate: Today.AddDays(-1));
        Assert.True(decommissioned.TryDecommission("Ersetzt", Today));
        var specification = new DueOrOverdueVehiclesSpecification(Today, warningMonths: 2);

        var matches = new[] { dueSoon, notDue, decommissioned }
            .Where(specification.Criteria!.Compile())
            .ToArray();

        Assert.Equal([dueSoon], matches);
    }

    [Fact]
    public void Filter_specification_applies_status_type_sorting_and_paging()
    {
        var type = CreateVehicleType();
        var first = CreateVehicle(type, "B-1000");
        var second = CreateVehicle(type, "B-2000");
        var third = CreateVehicle(type, "B-3000");
        var specification = new VehiclesFilterSpecification(
            null, VehicleStatus.Operational, type.Id.Value, "LICENSEPLATE", descending: true, pageNumber: 1, pageSize: 2);

        var matches = specification.OrderByDescending!(new[] { first, second, third }.AsQueryable())
            .Skip(specification.Skip!.Value)
            .Take(specification.Take!.Value)
            .ToArray();

        Assert.Equal([third, second], matches);
        Assert.NotNull(specification.Criteria);
    }

    [Fact]
    public void Validators_reject_empty_ids_invalid_due_dates_and_negative_warning_periods()
    {
        Assert.False(new CreateVehicleCommandValidator().Validate(CreateCommand(Guid.Empty)).IsValid);
        Assert.False(new CreateVehicleCommandValidator().Validate(CreateCommand(Guid.NewGuid()) with { CurrentMileage = -1 }).IsValid);
        Assert.False(new RecordVehicleMaintenanceCommandValidator().Validate(new RecordVehicleMaintenanceCommand(
            Guid.NewGuid(), VehicleMaintenanceType.Maintenance, Today, "Werkstatt", "Abgeschlossen", Today)).IsValid);
        Assert.False(new RecordVehicleTripCommandValidator().Validate(new RecordVehicleTripCommand(
            Guid.NewGuid(), Today.ToDateTime(TimeOnly.MinValue), Today.ToDateTime(TimeOnly.MinValue), 10, 10, "", "")).IsValid);
        Assert.False(new RecordVehicleTripCommandValidator().Validate(new RecordVehicleTripCommand(
            Guid.NewGuid(), Today.ToDateTime(TimeOnly.MinValue), Today.ToDateTime(TimeOnly.MinValue).AddHours(1), 10, 10, "Fahrer", "Grund")).IsValid);
        Assert.False(new UpdateVehicleWarningSettingsCommandValidator()
            .Validate(new UpdateVehicleWarningSettingsCommand(-1)).IsValid);
        Assert.False(new GetVehiclesQueryValidator().Validate(new GetVehiclesQuery(PageNumber: 0)).IsValid);
        Assert.False(new GetVehiclesQueryValidator().Validate(new GetVehiclesQuery(PageNumber: int.MaxValue)).IsValid);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string requestedPermission, CancellationToken _) => Task.FromResult(
                requestedPermission == permission
                    ? OperationResult.Success()
                    : OperationResult.Failure(new ResultError(
                        "Authorization.PermissionDenied", "Für diese Aktion fehlt die erforderliche Berechtigung.", ResultErrorType.Forbidden))));
        return authorization;
    }

    private static Mock<IRepository<Vehicle>> CreateVehicleRepository(Vehicle vehicle)
    {
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        vehicles.Setup(repository => repository.CountAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        vehicles.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([vehicle]);
        return vehicles;
    }

    private static Mock<IRepository<VehicleType>> CreateTypeRepository(VehicleType vehicleType)
    {
        var vehicleTypes = new Mock<IRepository<VehicleType>>();
        vehicleTypes.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<VehicleType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicleType);
        vehicleTypes.Setup(repository => repository.AddAsync(It.IsAny<VehicleType>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return vehicleTypes;
    }

    private static Mock<IRepository<MedicalDevice>> CreateDeviceRepository(MedicalDevice medicalDevice)
    {
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(medicalDevice);
        devices.Setup(repository => repository.CountAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        devices.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([medicalDevice]);
        return devices;
    }

    private static Mock<IRepository<MedicalDeviceSettings>> CreateDeviceSettingsRepository()
    {
        var settings = new Mock<IRepository<MedicalDeviceSettings>>();
        settings.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceSettings>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MedicalDeviceSettings.CreateDefault());
        return settings;
    }

    private static Mock<IRepository<VehicleSettings>> CreateVehicleSettingsRepository(VehicleSettings vehicleSettings)
    {
        var settings = new Mock<IRepository<VehicleSettings>>();
        settings.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<VehicleSettings>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicleSettings);
        return settings;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static IVehicleClock CreateClock()
    {
        var clock = new Mock<IVehicleClock>();
        clock.Setup(value => value.GetCurrentDate()).Returns(Today);
        return clock.Object;
    }

    private static IVehicleStatusSynchronizer CreateVehicleSynchronizer()
    {
        var synchronizer = new Mock<IVehicleStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return synchronizer.Object;
    }

    private static IMedicalDeviceStatusSynchronizer CreateDeviceSynchronizer()
    {
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return synchronizer.Object;
    }

    private static VehicleType CreateVehicleType()
    {
        Assert.True(VehicleType.TryCreate(VehicleTypeId.New(), "RTW", out var vehicleType));
        return vehicleType!;
    }

    private static Vehicle CreateVehicle(
        VehicleType vehicleType,
        string licensePlate,
        DateOnly? nextTechnicalInspectionDueDate = null,
        DateOnly? nextMaintenanceDueDate = null)
    {
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(), licensePlate, "Rufname", vehicleType, "Hersteller", "Modell", 2020,
            0, nextTechnicalInspectionDueDate ?? Today.AddYears(1), nextMaintenanceDueDate, Today, out var vehicle));
        return vehicle!;
    }

    private static MedicalDevice CreateDevice()
    {
        Assert.True(InventoryNumber.TryCreate("MED-100", out var inventoryNumber));
        Assert.True(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Lager", null, out var assignment));
        Assert.True(MedicalDeviceCategory.TryCreate(
            new MedicalDeviceCategoryId(Guid.NewGuid()), "Defibrillator", out var category));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(), inventoryNumber, "SER-100", "Hersteller", "Modell", category,
            Today.AddYears(-1), assignment, new InspectionInterval(12), Today.AddYears(1), Today, 2, out var device));
        return device!;
    }

    private static CreateVehicleCommand CreateCommand(Guid vehicleTypeId) => new(
        "B-1234", "Rufname", vehicleTypeId, "Hersteller", "Modell", 2020, Today.AddYears(1), null);
}