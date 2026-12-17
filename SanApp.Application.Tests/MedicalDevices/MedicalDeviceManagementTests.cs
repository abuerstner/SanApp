using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Tests.MedicalDevices;

public sealed class MedicalDeviceManagementTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    [Fact]
    public async Task Create_stores_a_valid_custom_image_and_returns_its_protected_url()
    {
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.AddAsync(It.IsAny<MedicalDevice>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var handler = new CreateMedicalDeviceCommandHandler(
            CreateAuthorization().Object,
            devices.Object,
            new Mock<IRepository<Vehicle>>().Object,
            CreateCategoryRepository().Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer(),
            CreateInventoryNumberGenerator().Object);
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };

        var result = await handler.Handle(CreateCommand() with
        {
            ImageData = imageData,
            ImageContentType = "image/png"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        var savedDevice = Assert.IsType<MedicalDevice>(Assert.Single(
            devices.Invocations, invocation => invocation.Method.Name == nameof(IRepository<MedicalDevice>.AddAsync)).Arguments[0]);
        Assert.Equal(imageData, savedDevice.ImageData);
        Assert.Equal($"/medical-device-images/{result.Value.Id:D}", result.Value.ImageUrl);
        Assert.True(result.Value.HasCustomImage);
    }

    [Fact]
    public void Medical_device_result_uses_the_category_image_when_no_individual_image_exists()
    {
        var result = MedicalDeviceResult.From(CreateDevice("MED-100"));

        Assert.False(result.HasCustomImage);
        Assert.Equal("/pictures/EKG.jpeg", result.ImageUrl);
    }

    [Fact]
    public void Medical_device_result_uses_the_uploaded_category_image_when_no_individual_image_exists()
    {
        var device = CreateDevice("MED-100");
        Assert.True(device.Category.TrySetImage([0xff, 0xd8, 0xff], "image/jpeg"));

        var result = MedicalDeviceResult.From(device);

        Assert.False(result.HasCustomImage);
        Assert.Equal($"/medical-device-category-images/{device.CategoryId.Value:D}", result.ImageUrl);
    }

    [Fact]
    public async Task Get_medical_device_image_requires_view_permission_and_returns_the_stored_image()
    {
        var device = CreateDevice("MED-100");
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
        Assert.True(device.TrySetImage(imageData, "image/png"));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var handler = new GetMedicalDeviceImageQueryHandler(
            CreateAuthorization(PermissionCatalog.MedicalDevicesView).Object,
            devices.Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new GetMedicalDeviceImageQuery(device.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(imageData, result.Value.Content);
        Assert.Equal("image/png", result.Value.ContentType);
    }

    [Fact]
    public async Task Create_requires_manage_permission_and_assigns_the_next_inventory_number()
    {
        var authorization = CreateAuthorization();
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.AddAsync(It.IsAny<MedicalDevice>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var settings = CreateSettingsRepository();
        var inventoryNumberGenerator = CreateInventoryNumberGenerator();
        var handler = new CreateMedicalDeviceCommandHandler(
            authorization.Object,
            devices.Object,
            new Mock<IRepository<Vehicle>>().Object,
            CreateCategoryRepository().Object,
            settings.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer(),
            inventoryNumberGenerator.Object);

        var result = await handler.Handle(CreateCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("MED-000001", Assert.IsType<MedicalDeviceResult>(result.Value).InventoryNumber);
        devices.Verify(repository => repository.AddAsync(
            It.Is<MedicalDevice>(device => device.NormalizedInventoryNumber == "MED-000001"),
            It.IsAny<CancellationToken>()), Times.Once);
        inventoryNumberGenerator.Verify(generator => generator.GenerateNextAsync(It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_stores_vehicle_location_with_radio_call_sign_before_license_plate()
    {
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.AddAsync(It.IsAny<MedicalDevice>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var vehicle = CreateVehicle();
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        var handler = new CreateMedicalDeviceCommandHandler(
            CreateAuthorization().Object,
            devices.Object,
            vehicles.Object,
            CreateCategoryRepository().Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer(),
            CreateInventoryNumberGenerator().Object);

        var result = await handler.Handle(CreateCommand() with
        {
            AssignmentType = DeviceAssignmentType.Vehicle,
            LocationReference = vehicle.Id.Value.ToString("D")
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal($"{vehicle.RadioCallSign} – {vehicle.LicensePlate}", result.Value!.LocationLabel);
    }

    [Fact]
    public async Task Create_is_rejected_without_manage_permission()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "Authorization.PermissionDenied", "Für diese Aktion fehlt die erforderliche Berechtigung.", ResultErrorType.Forbidden)));
        var devices = new Mock<IRepository<MedicalDevice>>();
        var inventoryNumberGenerator = CreateInventoryNumberGenerator();
        var handler = new CreateMedicalDeviceCommandHandler(
            authorization.Object,
            devices.Object,
            new Mock<IRepository<Vehicle>>().Object,
            CreateCategoryRepository().Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer(),
            inventoryNumberGenerator.Object);

        var result = await handler.Handle(CreateCommand(), CancellationToken.None);

        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        devices.Verify(repository => repository.AddAsync(It.IsAny<MedicalDevice>(), It.IsAny<CancellationToken>()), Times.Never);
        inventoryNumberGenerator.Verify(generator => generator.GenerateNextAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_preserves_the_assigned_inventory_number_and_rejects_decommissioned_changes()
    {
        var device = CreateDevice("MED-001");
        var authorization = CreateAuthorization();
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var settings = CreateSettingsRepository();
        var handler = new UpdateMedicalDeviceCommandHandler(
            authorization.Object,
            devices.Object,
            new Mock<IRepository<Vehicle>>().Object,
            CreateCategoryRepository().Object,
            settings.Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer());

        var updateResult = await handler.Handle(UpdateCommand(device.Id.Value), CancellationToken.None);
        Assert.True(updateResult.IsSuccess);
        Assert.Equal("MED-001", device.InventoryNumber.Value);

        Assert.True(device.Decommission(Today, 2));
        var decommissionedResult = await handler.Handle(UpdateCommand(device.Id.Value), CancellationToken.None);
        Assert.Contains(decommissionedResult.Errors, error => error.Type == ResultErrorType.Conflict);
        Assert.Equal("MED-001", device.InventoryNumber.Value);
    }

    [Fact]
    public async Task Update_can_assign_device_to_active_vehicle_using_vehicle_reference()
    {
        var device = CreateDevice("MED-001");
        var vehicle = CreateVehicle();
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        var handler = new UpdateMedicalDeviceCommandHandler(
            CreateAuthorization().Object,
            devices.Object,
            vehicles.Object,
            CreateCategoryRepository().Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer());
        var command = UpdateCommand(device.Id.Value) with
        {
            AssignmentType = DeviceAssignmentType.Vehicle,
            LocationReference = vehicle.Id.Value.ToString("D")
        };

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(DeviceAssignmentType.Vehicle, device.LocationOrAssignment.Type);
        Assert.Equal(vehicle.Id.Value.ToString("D"), device.LocationOrAssignment.Reference);
        Assert.Equal($"{vehicle.RadioCallSign} – {vehicle.LicensePlate}", device.LocationOrAssignment.Label);
    }

    [Fact]
    public async Task Update_rejects_assignment_to_unknown_or_decommissioned_vehicle()
    {
        var device = CreateDevice("MED-001");
        var vehicle = CreateVehicle();
        Assert.True(vehicle.TryDecommission("Ersetzt", Today));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        var handler = new UpdateMedicalDeviceCommandHandler(
            CreateAuthorization().Object,
            devices.Object,
            vehicles.Object,
            CreateCategoryRepository().Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer());

        var result = await handler.Handle(UpdateCommand(device.Id.Value) with
        {
            AssignmentType = DeviceAssignmentType.Vehicle,
            LocationReference = vehicle.Id.Value.ToString("D")
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "MedicalDevices.InvalidVehicle");
        Assert.Equal(DeviceAssignmentType.FreeText, device.LocationOrAssignment.Type);
    }

    [Fact]
    public async Task Lock_unlock_and_decommission_require_manage_permission_and_preserve_irreversibility()
    {
        var device = CreateDevice("MED-001");
        var authorization = CreateAuthorization();
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var settings = CreateSettingsRepository();
        var unitOfWork = CreateUnitOfWork();
        var clock = CreateClock();
        var statusSynchronizer = CreateStatusSynchronizer();
        var lockHandler = new LockMedicalDeviceCommandHandler(
            authorization.Object, devices.Object, settings.Object, unitOfWork.Object, clock, statusSynchronizer);
        var unlockHandler = new UnlockMedicalDeviceCommandHandler(
            authorization.Object, devices.Object, settings.Object, unitOfWork.Object, clock, statusSynchronizer);
        var decommissionHandler = new DecommissionMedicalDeviceCommandHandler(
            authorization.Object, devices.Object, settings.Object, unitOfWork.Object, clock, statusSynchronizer);

        Assert.True((await lockHandler.Handle(new LockMedicalDeviceCommand(device.Id.Value), CancellationToken.None)).IsSuccess);
        Assert.True(device.IsManuallyLocked);
        Assert.True((await unlockHandler.Handle(new UnlockMedicalDeviceCommand(device.Id.Value), CancellationToken.None)).IsSuccess);
        Assert.False(device.IsManuallyLocked);
        Assert.True((await decommissionHandler.Handle(
            new DecommissionMedicalDeviceCommand(device.Id.Value), CancellationToken.None)).IsSuccess);
        Assert.True(device.IsDecommissioned);
        Assert.False((await unlockHandler.Handle(new UnlockMedicalDeviceCommand(device.Id.Value), CancellationToken.None)).IsSuccess);
        Assert.Equal(4, authorization.Invocations.Count(invocation => invocation.Method.Name == nameof(ICurrentUserAuthorization.EnsurePermissionAsync)));
    }

    [Fact]
    public async Task Record_inspection_requires_inspect_permission_and_updates_result_and_device()
    {
        var device = CreateDevice("MED-001");
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesInspect);
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var handler = new RecordDeviceInspectionCommandHandler(
            authorization.Object,
            devices.Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer());

        var result = await handler.Handle(
            new RecordDeviceInspectionCommand(
                device.Id.Value, Today, "Prüfstelle", InspectionOutcome.Failed, "Sichtprüfung"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(DeviceStatus.Defective, device.Status);
        Assert.True(device.IsInspectionLocked);
        Assert.Single(device.Inspections);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesInspect, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Record_inspection_rejects_an_older_date_with_the_domain_message()
    {
        var device = CreateDevice("MED-001");
        Assert.True(device.TryRecordInspection(
            Today, "Prüfstelle", InspectionOutcome.Passed, "Sichtprüfung", Today, 2, out _, out _));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var handler = new RecordDeviceInspectionCommandHandler(
            CreateAuthorization(PermissionCatalog.MedicalDevicesInspect).Object,
            devices.Object,
            CreateSettingsRepository().Object,
            CreateUnitOfWork().Object,
            CreateClock(),
            CreateStatusSynchronizer());

        var result = await handler.Handle(
            new RecordDeviceInspectionCommand(
                device.Id.Value, Today.AddDays(-1), "Prüfstelle", InspectionOutcome.Passed, "Ältere Prüfung"),
            CancellationToken.None);

        Assert.Contains(result.Errors, error =>
            error.Message == "Das Prüfdatum darf nicht vor dem Datum der zuletzt erfassten Prüfung liegen.");
        Assert.Single(device.Inspections);
    }

    [Fact]
    public async Task Medical_device_queries_require_view_permission_and_return_paged_count()
    {
        var device = CreateDevice("MED-001");
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.CountAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);
        devices.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<MedicalDevice>)[device]);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesView);
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new GetMedicalDevicesQueryHandler(
            authorization.Object, devices.Object, new Mock<IRepository<Vehicle>>().Object,
            CreateUnitOfWork().Object, synchronizer.Object);

        var result = await handler.Handle(new GetMedicalDevicesQuery(PageNumber: 2, PageSize: 1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var deviceList = Assert.IsType<MedicalDeviceListResult>(result.Value);
        Assert.Equal(3, deviceList.TotalCount);
        Assert.Equal(2, deviceList.PageNumber);
        Assert.Single(deviceList.Devices);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesView, It.IsAny<CancellationToken>()), Times.Once);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Medical_device_list_shows_vehicle_radio_call_sign_before_license_plate()
    {
        var vehicle = CreateVehicle();
        var device = CreateDevice("MED-001");
        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.Vehicle,
            $"{vehicle.LicensePlate} – {vehicle.RadioCallSign}",
            vehicle.Id.Value.ToString("D"),
            out var assignment));
        Assert.True(device.TryUpdateLocationAssignment(assignment, Today, 2));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.CountAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        devices.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<MedicalDevice>)[device]);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesView);
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var vehicles = new Mock<IRepository<Vehicle>>();
        vehicles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Vehicle>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(vehicle);
        var handler = new GetMedicalDevicesQueryHandler(
            authorization.Object, devices.Object, vehicles.Object, CreateUnitOfWork().Object, synchronizer.Object);

        var result = await handler.Handle(new GetMedicalDevicesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal($"{vehicle.RadioCallSign} – {vehicle.LicensePlate}", Assert.Single(result.Value!.Devices).LocationLabel);
    }

    [Fact]
    public async Task Medical_device_details_require_view_permission_and_include_inspection_history()
    {
        var device = CreateDevice("MED-001");
        Assert.True(device.TryRecordInspection(
            Today,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            Today,
            2,
            out var inspection,
            out _));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesView);
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new GetMedicalDeviceByIdQueryHandler(
            authorization.Object, devices.Object, CreateUnitOfWork().Object, synchronizer.Object);

        var result = await handler.Handle(new GetMedicalDeviceByIdQuery(device.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var deviceResult = Assert.IsType<MedicalDeviceResult>(result.Value);
        var inspectionResult = Assert.Single(deviceResult.Inspections);
        Assert.Equal(inspection!.Id, inspectionResult.Id);
        Assert.Equal(inspection.NextInspectionDueDate, inspectionResult.NextInspectionDueDate);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesView, It.IsAny<CancellationToken>()), Times.Once);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Once);
        devices.Verify(repository => repository.FirstOrDefaultAsync(
            It.Is<Specification<MedicalDevice>>(specification => specification.Includes.Count == 2),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Medical_device_management_query_requires_manage_and_returns_only_editable_fields()
    {
        var device = CreateDevice("MED-001");
        Assert.True(device.TryRecordInspection(
            Today,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            Today,
            2,
            out _,
            out _));
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        var authorization = CreateAuthorization(PermissionCatalog.MedicalDevicesManage);
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new GetMedicalDeviceForManagementQueryHandler(
            authorization.Object, devices.Object, CreateUnitOfWork().Object, synchronizer.Object);

        var result = await handler.Handle(
            new GetMedicalDeviceForManagementQuery(device.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var deviceResult = Assert.IsType<MedicalDeviceManagementResult>(result.Value);
        Assert.Equal(device.InventoryNumber.Value, deviceResult.InventoryNumber);
        Assert.Equal(device.NextInspectionDueDate, deviceResult.NextInspectionDueDate);
        Assert.Single(device.Inspections);
        Assert.DoesNotContain(typeof(MedicalDeviceManagementResult).GetProperties(), property => property.Name == "Inspections");
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()), Times.Once);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Once);
        devices.Verify(repository => repository.FirstOrDefaultAsync(
            It.Is<Specification<MedicalDevice>>(specification => specification.Includes.Count == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Medical_device_management_query_rejects_missing_manage_permission()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "Authorization.PermissionDenied",
                "Für diese Aktion fehlt die erforderliche Berechtigung.",
                ResultErrorType.Forbidden)));
        var devices = new Mock<IRepository<MedicalDevice>>();
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        var handler = new GetMedicalDeviceForManagementQueryHandler(
            authorization.Object, devices.Object, CreateUnitOfWork().Object, synchronizer.Object);

        var result = await handler.Handle(
            new GetMedicalDeviceForManagementQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        devices.Verify(repository => repository.FirstOrDefaultAsync(
            It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()), Times.Never);
        synchronizer.Verify(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Medical_device_management_query_rejects_missing_and_decommissioned_devices()
    {
        var devices = new Mock<IRepository<MedicalDevice>>();
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MedicalDevice?)null);
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new GetMedicalDeviceForManagementQueryHandler(
            CreateAuthorization(PermissionCatalog.MedicalDevicesManage).Object,
            devices.Object,
            CreateUnitOfWork().Object,
            synchronizer.Object);

        var missing = await handler.Handle(
            new GetMedicalDeviceForManagementQuery(Guid.NewGuid()), CancellationToken.None);
        var decommissionedDevice = CreateDevice("MED-002");
        Assert.True(decommissionedDevice.Decommission(Today, 2));
        devices.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDevice>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(decommissionedDevice);
        var decommissioned = await handler.Handle(
            new GetMedicalDeviceForManagementQuery(decommissionedDevice.Id.Value), CancellationToken.None);

        Assert.Contains(missing.Errors, error => error.Type == ResultErrorType.NotFound);
        Assert.Contains(decommissioned.Errors, error => error.Type == ResultErrorType.Conflict);
    }

    [Fact]
    public void Medical_device_filter_specification_filters_and_pages_results()
    {
        var matchingDevice = CreateDevice("MED-001");
        var otherDevice = CreateDevice("MED-002");
        var specification = new MedicalDevicesFilterSpecification(
            "med-001", DeviceStatus.Operational, TestCategoryId, "Sanitätsraum", "InventoryNumber", false, 2, 1);

        Assert.True(specification.Criteria!.Compile()(matchingDevice));
        Assert.False(specification.Criteria.Compile()(otherDevice));
        Assert.Equal(1, specification.Skip);
        Assert.Equal(1, specification.Take);
    }

    [Fact]
    public void Medical_device_query_validator_rejects_invalid_sorting_and_page_number()
    {
        var validator = new GetMedicalDevicesQueryValidator();

        var invalidSorting = validator.Validate(new GetMedicalDevicesQuery(SortBy: "Status"));
        var invalidPage = validator.Validate(new GetMedicalDevicesQuery(PageNumber: 1, PageSize: 0));
        var invalidPageNumber = validator.Validate(new GetMedicalDevicesQuery(PageNumber: 0));

        Assert.Contains(invalidSorting.Errors, error => error.ErrorMessage == "Die Sortierung ist ungültig.");
        Assert.False(invalidPage.IsValid);
        Assert.False(invalidPageNumber.IsValid);
    }

    [Fact]
    public void Validators_reject_empty_identity_missing_fields_and_nonpositive_interval()
    {
        var createValidator = new CreateMedicalDeviceCommandValidator();
        var updateValidator = new UpdateMedicalDeviceCommandValidator();
        var command = CreateCommand() with { InspectionIntervalMonths = 0 };

        var createErrors = createValidator.Validate(command).Errors;
        var updateErrors = updateValidator.Validate(UpdateCommand(Guid.Empty) with { InspectionIntervalMonths = 0 }).Errors;

        Assert.True(createErrors.Count >= 1);
        Assert.True(updateErrors.Count >= 2);
        Assert.False(new LockMedicalDeviceCommandValidator().Validate(new LockMedicalDeviceCommand(Guid.Empty)).IsValid);
        Assert.False(new UnlockMedicalDeviceCommandValidator().Validate(new UnlockMedicalDeviceCommand(Guid.Empty)).IsValid);
        Assert.False(new DecommissionMedicalDeviceCommandValidator()
            .Validate(new DecommissionMedicalDeviceCommand(Guid.Empty)).IsValid);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(
        string permission = PermissionCatalog.MedicalDevicesManage)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                permission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<IRepository<MedicalDeviceSettings>> CreateSettingsRepository()
    {
        var settings = new Mock<IRepository<MedicalDeviceSettings>>();
        settings.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceSettings>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MedicalDeviceSettings.CreateDefault());
        return settings;
    }

    private static readonly Guid TestCategoryId = Guid.Parse("e8b3d89e-8b16-470e-a85d-3d953e6b3f1f");

    private static Mock<IRepository<MedicalDeviceCategory>> CreateCategoryRepository()
    {
        var repository = new Mock<IRepository<MedicalDeviceCategory>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<MedicalDeviceCategory>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateCategory());
        return repository;
    }

    private static MedicalDeviceCategory CreateCategory()
    {
        Assert.True(MedicalDeviceCategory.TryCreate(
            new MedicalDeviceCategoryId(TestCategoryId), "Defibrillator", out var category, "/pictures/EKG.jpeg"));
        return category!;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static IMedicalDeviceClock CreateClock()
    {
        var clock = new Mock<IMedicalDeviceClock>();
        clock.Setup(value => value.GetCurrentDate()).Returns(Today);
        return clock.Object;
    }

    private static IMedicalDeviceStatusSynchronizer CreateStatusSynchronizer()
    {
        var synchronizer = new Mock<IMedicalDeviceStatusSynchronizer>();
        synchronizer.Setup(service => service.SynchronizeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return synchronizer.Object;
    }

    private static Mock<IMedicalDeviceInventoryNumberGenerator> CreateInventoryNumberGenerator(string inventoryNumber = "MED-000001")
    {
        var generator = new Mock<IMedicalDeviceInventoryNumberGenerator>();
        generator.Setup(service => service.GenerateNextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(inventoryNumber);
        return generator;
    }

    private static CreateMedicalDeviceCommand CreateCommand() => new(
        "SER-001",
        "Hersteller",
        "Modell",
        TestCategoryId,
        new DateOnly(2024, 1, 1),
        DeviceAssignmentType.FreeText,
        "Sanitätsraum",
        null,
        12,
        Today.AddYears(1));

    private static UpdateMedicalDeviceCommand UpdateCommand(Guid id) => new(
        id,
        "SER-001",
        "Hersteller",
        "Modell",
        TestCategoryId,
        new DateOnly(2024, 1, 1),
        DeviceAssignmentType.FreeText,
        "Sanitätsraum",
        null,
        12,
        Today.AddYears(1));

    private static MedicalDevice CreateDevice(string inventoryNumber)
    {
        Assert.True(InventoryNumber.TryCreate(inventoryNumber, out var number));
        Assert.True(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Sanitätsraum", null, out var assignment));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(), number, "SER-001", "Hersteller", "Modell", CreateCategory(),
            new DateOnly(2024, 1, 1), assignment, new InspectionInterval(12), Today.AddYears(1), Today, 2, out var device));
        return Assert.IsType<MedicalDevice>(device);
    }

    private static Vehicle CreateVehicle()
    {
        var vehicleType = VehicleType.CreateDefaultTypes().First();
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(), "B-5678", "Rufname", vehicleType, "Hersteller", "Modell", 2020, 1000,
            Today.AddYears(1), null, Today, out var vehicle));
        return Assert.IsType<Vehicle>(vehicle);
    }
}