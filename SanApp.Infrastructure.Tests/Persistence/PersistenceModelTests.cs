using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Moq;
using System.Collections.Concurrent;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class PersistenceModelTests
{
    private static readonly ConcurrentDictionary<string, MedicalDeviceCategory> TestCategories = new(StringComparer.OrdinalIgnoreCase);
    [Fact]
    public void Model_has_unique_identity_email_and_program_user_link()
    {
        using var context = CreateContext();
        var user = context.Model.FindEntityType(typeof(SanAppIdentityUser));

        Assert.NotNull(user);
        Assert.Contains(user.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanAppIdentityUser.NormalizedEmail)));
        Assert.Contains(user.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanAppIdentityUser.ProgramUserId)));
    }

    [Fact]
    public void Model_enforces_unique_normalized_role_names()
    {
        using var context = CreateContext();
        var role = context.Model.FindEntityType(typeof(SanApp.Domain.Roles.Role));

        Assert.NotNull(role);
        Assert.Contains(role.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanApp.Domain.Roles.Role.NormalizedName)));
    }

    [Fact]
    public void Model_enforces_unique_permission_keys_and_composite_assignment_keys()
    {
        using var context = CreateContext();
        var permission = context.Model.FindEntityType(typeof(SanApp.Domain.Permissions.Permission));
        var grant = context.Model.FindEntityType(typeof(SanApp.Domain.Roles.RolePermissionGrant));
        var userRole = context.Model.FindEntityType(typeof(SanApp.Domain.Users.ProgramUserRole));

        Assert.NotNull(permission);
        Assert.Contains(permission.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanApp.Domain.Permissions.Permission.Key)));
        Assert.NotNull(grant);
        Assert.Equal(
            [nameof(SanApp.Domain.Roles.RolePermissionGrant.RoleId), nameof(SanApp.Domain.Roles.RolePermissionGrant.PermissionKey)],
            grant.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.NotNull(userRole);
        Assert.Equal(
            [nameof(SanApp.Domain.Users.ProgramUserRole.ProgramUserId), nameof(SanApp.Domain.Users.ProgramUserRole.RoleId)],
            userRole.FindPrimaryKey()!.Properties.Select(property => property.Name));
    }

    [Fact]
    public void Model_includes_domain_persistence_configurations()
    {
        using var context = CreateContext();
        var model = context.Model;

        Assert.NotNull(model.FindEntityType("SanApp.Domain.Users.ProgramUser"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Roles.Role"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Permissions.Permission"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Users.ProgramUserRole"));
    }

    [Fact]
    public void Medical_device_model_enforces_unique_inventory_and_seeds_singleton_settings()
    {
        using var context = CreateContext();
        var device = context.Model.FindEntityType(typeof(MedicalDevice));
        var inspection = context.Model.FindEntityType(typeof(DeviceInspection));
        var settings = context.Model.FindEntityType(typeof(MedicalDeviceSettings));
        var category = context.Model.FindEntityType(typeof(MedicalDeviceCategory));
        var vehicle = context.Model.FindEntityType(typeof(Vehicle));

        Assert.NotNull(device);
        Assert.Contains(device.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(MedicalDevice.NormalizedInventoryNumber)));
        Assert.NotNull(inspection);
        Assert.Equal(typeof(MedicalDeviceId), inspection.FindProperty(nameof(DeviceInspection.MedicalDeviceId))!.ClrType);
        Assert.NotNull(settings);
        Assert.Contains(settings.GetProperties(), property => property.Name == nameof(MedicalDeviceSettings.WarningMonths));
        Assert.Contains(settings.GetProperties(), property => property.Name == nameof(MedicalDeviceSettings.DefaultInspectionIntervalMonths));
        Assert.NotNull(category);
        Assert.Contains(category.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(MedicalDeviceCategory.NormalizedName)));
        Assert.Contains(device.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(MedicalDeviceCategory)
            && foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Equal(typeof(byte[]), device!.FindProperty(nameof(MedicalDevice.ImageData))!.ClrType);
        Assert.Equal(typeof(byte[]), vehicle!.FindProperty(nameof(Vehicle.ImageData))!.ClrType);
        Assert.NotNull(category!.FindProperty(nameof(MedicalDeviceCategory.ImagePath)));
    }

    [Fact]
    public async Task Ensure_created_persists_default_medical_device_settings()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        var settings = await context.MedicalDeviceSettings.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(2, settings.WarningMonths);
        Assert.Equal(12, settings.DefaultInspectionIntervalMonths);
    }

    [Fact]
    public void Vehicle_model_has_unique_normalized_plates_restricted_types_and_cascading_history()
    {
        using var context = CreateContext();
        var vehicle = context.Model.FindEntityType(typeof(Vehicle));
        var maintenanceRecord = context.Model.FindEntityType(typeof(VehicleMaintenanceRecord));
        var mileageEntry = context.Model.FindEntityType(typeof(VehicleMileageEntry));
        var tripRecord = context.Model.FindEntityType(typeof(VehicleTripRecord));
        var designModel = context.GetService<IDesignTimeModel>().Model;
        var vehicleWithConstraints = designModel.FindEntityType(typeof(Vehicle));
        var maintenanceWithConstraints = designModel.FindEntityType(typeof(VehicleMaintenanceRecord));
        var mileageWithConstraints = designModel.FindEntityType(typeof(VehicleMileageEntry));
        var tripWithConstraints = designModel.FindEntityType(typeof(VehicleTripRecord));
        var settings = designModel.FindEntityType(typeof(VehicleSettings));

        Assert.NotNull(vehicle);
        Assert.Contains(vehicle.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(Vehicle.NormalizedLicensePlate)));
        Assert.NotNull(maintenanceRecord);
        Assert.NotNull(mileageEntry);
        Assert.NotNull(tripRecord);
        Assert.Equal(
            "timestamp without time zone",
            tripRecord.FindProperty(nameof(VehicleTripRecord.StartedAt))!.GetColumnType());
        Assert.Equal(
            "timestamp without time zone",
            tripRecord.FindProperty(nameof(VehicleTripRecord.EndedAt))!.GetColumnType());
        Assert.NotNull(vehicleWithConstraints);
        Assert.NotNull(maintenanceWithConstraints);
        Assert.NotNull(mileageWithConstraints);
        Assert.NotNull(tripWithConstraints);
        Assert.NotNull(settings);
        Assert.Contains(vehicleWithConstraints.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_Vehicles_CurrentMileage_NonNegative");
        Assert.Contains(maintenanceWithConstraints.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_VehicleMaintenanceRecords_MileageAtRecord_NonNegative");
        Assert.Contains(mileageWithConstraints.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_VehicleMileageEntries_Mileage_NonNegative");
        Assert.Contains(tripWithConstraints.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_VehicleTripRecords_EndMileage_NonNegative");
        Assert.Contains(tripWithConstraints.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_VehicleTripRecords_EndAfterStart");
        Assert.Contains(settings.GetCheckConstraints(), constraint => constraint.Name == "CK_VehicleSettings_Singleton");
        Assert.Contains(vehicle.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(VehicleType)
            && foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(maintenanceRecord.GetForeignKeys(), foreignKey => foreignKey.DeleteBehavior == DeleteBehavior.Cascade);
        Assert.Contains(mileageEntry.GetForeignKeys(), foreignKey => foreignKey.DeleteBehavior == DeleteBehavior.Cascade);
        Assert.Contains(tripRecord.GetForeignKeys(), foreignKey => foreignKey.DeleteBehavior == DeleteBehavior.Cascade);
    }

    [Fact]
    public async Task Ensure_created_persists_vehicle_type_seeds_and_two_month_warning_settings()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        var types = await context.VehicleTypes.OrderBy(vehicleType => vehicleType.Name)
            .Select(vehicleType => vehicleType.Name)
            .ToListAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        var typeImagePaths = await context.VehicleTypes.ToDictionaryAsync(
            vehicleType => vehicleType.Name,
            vehicleType => vehicleType.ImagePath,
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        var categoryImagePaths = await context.MedicalDeviceCategories.ToDictionaryAsync(
            category => category.Name,
            category => category.ImagePath,
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        var settings = await context.VehicleSettings.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(5, types.Count);
        Assert.Contains("RTW", types);
        Assert.Contains("KTW", types);
        Assert.Contains("NotfallKTW", types);
        Assert.Contains("NEF", types);
        Assert.Contains("Mannschaftstransportwagen", types);
        Assert.Equal("/pictures/RTW.jpeg", typeImagePaths["RTW"]);
        Assert.Equal("/pictures/NotfallRTW.jpeg", typeImagePaths["NotfallKTW"]);
        Assert.Equal("/pictures/Absaugpumpe.jpeg", categoryImagePaths["Absaugpumpe"]);
        Assert.Equal("/pictures/Beatmungsgerät.jpeg", categoryImagePaths["Beatmungsgerät"]);
        Assert.Equal("/pictures/EKG.jpeg", categoryImagePaths["EKG/Defi"]);
        Assert.Equal("/pictures/Pulsoxy.jpeg", categoryImagePaths["Pulsoxi"]);
        Assert.Equal(2, settings.WarningMonths);
    }

    [Fact]
    public async Task Database_persists_vehicle_maintenance_mileage_and_trip_histories()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var vehicleType = await context.VehicleTypes.SingleAsync(
            item => item.Name == "RTW", TestContext.Current.CancellationToken).ConfigureAwait(true);
        var currentDate = new DateOnly(2026, 12, 15);
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(), "B-5678", "Rufname 3", vehicleType, "Hersteller", "Modell", 2020, 1000,
            currentDate.AddYears(1), null, currentDate, out var vehicle));
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        Assert.True(vehicle!.TrySetImage(imageData, "image/jpeg"));
        Assert.True(vehicle.TryRecordMaintenance(
            VehicleMaintenanceType.Maintenance,
            currentDate,
            "Werkstatt",
            1000,
            "Wartung abgeschlossen",
            currentDate.AddMonths(6),
            currentDate,
            out _,
            out _));
        Assert.True(vehicle.TryRecordTrip(
            currentDate.ToDateTime(new TimeOnly(8, 0)),
            currentDate.ToDateTime(new TimeOnly(9, 0)),
            1025,
            "Max Mustermann",
            "Patiententransport",
            out _));
        context.Vehicles.Add(vehicle);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var vehicleId = vehicle.Id;
        context.ChangeTracker.Clear();

        var savedVehicle = await context.Vehicles
            .Include(item => item.MaintenanceRecords)
            .Include(item => item.MileageReadings)
            .Include(item => item.TripRecords)
            .SingleAsync(item => item.Id == vehicleId, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Single(savedVehicle.MaintenanceRecords);
        Assert.Equal(3, savedVehicle.MileageReadings.Count);
        Assert.Equal(1025, savedVehicle.CurrentMileage);
        var savedTrip = Assert.Single(savedVehicle.TripRecords);
        Assert.Equal("Max Mustermann", savedTrip.Driver);
        Assert.Equal("Patiententransport", savedTrip.Reason);
        Assert.Equal(currentDate.AddMonths(6), savedVehicle.NextMaintenanceDueDate);
        Assert.Equal(imageData, savedVehicle.ImageData);
    }

    [Fact]
    public async Task Database_rejects_duplicate_normalized_vehicle_license_plates()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var vehicleType = await context.VehicleTypes.SingleAsync(
            item => item.Name == "RTW", TestContext.Current.CancellationToken).ConfigureAwait(true);
        var currentDate = new DateOnly(2026, 12, 15);
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(), "B-1234", "Rufname 1", vehicleType, "Hersteller", "Modell", 2020, 1000,
            currentDate.AddYears(1), null, currentDate, out var first));
        Assert.True(Vehicle.TryCreate(
            VehicleId.New(), "b - 1234", "Rufname 2", vehicleType, "Hersteller", "Modell", 2020, 2000,
            currentDate.AddYears(1), null, currentDate, out var second));
        context.Vehicles.AddRange(first!, second!);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Database_rejects_duplicate_normalized_medical_device_inventory_numbers()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        context.MedicalDevices.Add(CreateMedicalDevice("MED 001"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        context.MedicalDevices.Add(CreateMedicalDevice("med 001"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Database_persists_inspection_sequence_for_same_day_history()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var device = CreateMedicalDevice("MED-002");
        var imageData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
        Assert.True(device.TrySetImage(imageData, "image/png"));
        Assert.True(device.TryRecordInspection(
            new DateOnly(2026, 12, 10), "Prüfstelle", InspectionOutcome.Failed, "Erstprüfung",
            new DateOnly(2026, 12, 10), 2, out _, out _));
        Assert.True(device.TryRecordInspection(
            new DateOnly(2026, 12, 10), "Prüfstelle", InspectionOutcome.Passed, "Nachprüfung",
            new DateOnly(2026, 12, 10), 2, out _, out _));
        context.MedicalDevices.Add(device);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        context.ChangeTracker.Clear();

        var loadedDevice = await context.MedicalDevices
            .Include(medicalDevice => medicalDevice.Inspections)
            .SingleAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal([1, 2], loadedDevice.Inspections.Select(inspection => inspection.Sequence));
        Assert.Equal(imageData, loadedDevice.ImageData);
        Assert.Equal(
            [InspectionOutcome.Failed, InspectionOutcome.Passed],
            loadedDevice.Inspections.Select(inspection => inspection.Outcome));
    }

    [Fact]
    public async Task Status_synchronizer_updates_cache_when_warning_period_or_berlin_date_changes()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var initialDate = new DateOnly(2026, 1, 31);
        var dueDate = initialDate.AddDays(75);
        var device = CreateMedicalDevice("MED-003", dueDate, initialDate);
        context.MedicalDevices.Add(device);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var clock = new Moq.Mock<SanApp.Application.MedicalDevices.IMedicalDeviceClock>();
        clock.SetupSequence(provider => provider.GetCurrentDate())
            .Returns(initialDate)
            .Returns(initialDate)
            .Returns(dueDate);
        var synchronizationLock = new Moq.Mock<SanApp.Application.MedicalDevices.IMedicalDeviceSynchronizationLock>();
        synchronizationLock.Setup(service => service.AcquireAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var synchronizer = new SanApp.Infrastructure.MedicalDevices.MedicalDeviceStatusSynchronizer(
            context, clock.Object, synchronizationLock.Object);

        Assert.True((await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).IsSuccess);
        Assert.Equal(DeviceStatus.Operational, device.Status);

        var settings = await context.MedicalDeviceSettings.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.True(settings.Update(3, 12));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.True((await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).IsSuccess);
        Assert.Equal(DeviceStatus.DueSoon, device.Status);
        Assert.Equal(1, await context.MedicalDevices.CountAsync(
            item => item.Status == DeviceStatus.DueSoon, TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.True((await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).IsSuccess);
        Assert.Equal(DeviceStatus.Overdue, device.Status);
        Assert.Equal(1, await context.MedicalDevices.CountAsync(
            item => item.Status == DeviceStatus.Overdue, TestContext.Current.CancellationToken).ConfigureAwait(true));
        synchronizationLock.Verify(service => service.AcquireAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task Medical_device_filter_specification_translates_to_database_search_sort_and_paging()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        context.MedicalDevices.AddRange(
            CreateMedicalDevice("MED-001", category: "Defibrillator"),
            CreateMedicalDevice("MED-002", category: "Pulsoximeter", locationLabel: "Fahrzeug 1"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var repository = new SanApp.Infrastructure.Persistence.Repositories.EfRepository<MedicalDevice>(
            context,
            new SanApp.Infrastructure.Persistence.Specifications.SpecificationEvaluator());
        var specification = new SanApp.Application.MedicalDevices.MedicalDevicesFilterSpecification(
            "med-001", DeviceStatus.DueSoon, CreateCategory("Defibrillator").Id.Value, "sanitätsraum", "DueDate", false, 1, 10);

        var totalCount = await repository.CountAsync(specification, TestContext.Current.CancellationToken).ConfigureAwait(true);
        var matches = await repository.ListAsync(specification, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(1, totalCount);
        Assert.Single(matches);
        Assert.Equal("MED-001", matches[0].InventoryNumber.Value);
    }

    [Fact]
    public async Task Category_specification_exposes_active_categories_and_selected_legacy_categories()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(token);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(token);
        var active = CreateCategory("Defibrillator");
        var inactive = CreateCategory("Altbestand");
        Assert.True(inactive.TryUpdate(inactive.Name, false));
        context.MedicalDeviceCategories.AddRange(active, inactive);
        await context.SaveChangesAsync(token);
        var repository = new SanApp.Infrastructure.Persistence.Repositories.EfRepository<MedicalDeviceCategory>(
            context, new SanApp.Infrastructure.Persistence.Specifications.SpecificationEvaluator());

        var activeCategories = await repository.ListAsync(
            new SanApp.Application.MedicalDevices.MedicalDeviceCategoriesSpecification(false, null), token);
        var selectedLegacyCategories = await repository.ListAsync(
            new SanApp.Application.MedicalDevices.MedicalDeviceCategoriesSpecification(false, inactive.Id.Value), token);
        var allCategories = await repository.ListAsync(
            new SanApp.Application.MedicalDevices.MedicalDeviceCategoriesSpecification(true, null), token);
        var existingCategory = await repository.FirstOrDefaultAsync(
            new SanApp.Application.MedicalDevices.MedicalDeviceCategoryByNormalizedNameSpecification("DEFIBRILLATOR"), token);
        var excludedCategory = await repository.FirstOrDefaultAsync(
            new SanApp.Application.MedicalDevices.MedicalDeviceCategoryByNormalizedNameSpecification(
                "DEFIBRILLATOR", active.Id), token);

        Assert.Contains(activeCategories, category => category.Id == active.Id);
        Assert.Equal(5, activeCategories.Count);
        Assert.Contains(selectedLegacyCategories, category => category.Id == inactive.Id);
        Assert.Equal(6, selectedLegacyCategories.Count);
        Assert.Equal(6, allCategories.Count);
        Assert.Equal(active.Id, existingCategory!.Id);
        Assert.Null(excludedCategory);
    }

    [Fact]
    public async Task Status_synchronization_is_visible_to_queries_and_rolls_back_with_transaction()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(token);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(token);
        var today = new DateOnly(2026, 12, 10);
        context.MedicalDevices.Add(CreateMedicalDevice("MED-004", today, today.AddDays(-1)));
        await context.SaveChangesAsync(token);
        var clock = new Mock<SanApp.Application.MedicalDevices.IMedicalDeviceClock>();
        clock.Setup(value => value.GetCurrentDate()).Returns(today);
        var synchronizationLock = new Mock<SanApp.Application.MedicalDevices.IMedicalDeviceSynchronizationLock>();
        synchronizationLock.Setup(value => value.AcquireAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var synchronizer = new SanApp.Infrastructure.MedicalDevices.MedicalDeviceStatusSynchronizer(
            context, clock.Object, synchronizationLock.Object);

        await using (var transaction = await context.Database.BeginTransactionAsync(token))
        {
            Assert.True((await synchronizer.SynchronizeAsync(token)).IsSuccess);
            Assert.Equal(1, await context.MedicalDevices.CountAsync(device => device.Status == DeviceStatus.Overdue, token));
            await transaction.RollbackAsync(token);
        }

        context.ChangeTracker.Clear();
        var savedDevice = await context.MedicalDevices.SingleAsync(token);
        var savedState = await context.MedicalDeviceStatusSyncStates.SingleAsync(token);
        Assert.Equal(DeviceStatus.DueSoon, savedDevice.Status);
        Assert.Null(savedState.LastSynchronizedDate);
    }

    [Fact]
    public async Task Failed_unit_of_work_discards_tracked_device_changes()
    {
        var token = TestContext.Current.CancellationToken;
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(token);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync(token);
        var device = CreateMedicalDevice("MED-005");
        context.MedicalDevices.Add(device);
        await context.SaveChangesAsync(token);
        var dispatcher = new Mock<SanApp.Infrastructure.Events.IDomainEventDispatcher>();
        var unitOfWork = new SanApp.Infrastructure.Persistence.Repositories.EfUnitOfWork(context, dispatcher.Object);

        var result = await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Assert.True(device.Lock(new DateOnly(2026, 12, 10), 2));
            return Task.FromResult(SanApp.Application.Common.Results.OperationResult.Failure(
                new SanApp.Application.Common.Results.ResultError(
                    "Test.Failure", "Fehler", SanApp.Application.Common.Results.ResultErrorType.Conflict)));
        }, token);
        Assert.False(result.IsSuccess);
        await context.SaveChangesAsync(token);
        context.ChangeTracker.Clear();

        var persistedDevice = await context.MedicalDevices.SingleAsync(token);
        Assert.False(persistedDevice.IsManuallyLocked);
    }

    private static MedicalDevice CreateMedicalDevice(
        string inventoryNumberValue,
        DateOnly? nextDueDate = null,
        DateOnly? currentDate = null,
        string category = "Defibrillator",
        string locationLabel = "Sanitätsraum")
    {
        Assert.True(InventoryNumber.TryCreate(inventoryNumberValue, out var inventoryNumber));
        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.FreeText, locationLabel, null, out var assignment));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(),
            inventoryNumber,
            "SER-001",
            "Hersteller",
            "Modell",
            CreateCategory(category),
            new DateOnly(2024, 1, 1),
            assignment,
            new InspectionInterval(12),
            nextDueDate ?? new DateOnly(2027, 1, 1),
            currentDate ?? new DateOnly(2026, 12, 10),
            2,
            out var device));
        return Assert.IsType<MedicalDevice>(device);
    }

    private static MedicalDeviceCategory CreateCategory(string name) => TestCategories.GetOrAdd(name, value =>
    {
        Assert.True(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), value, out var category));
        return category!;
    });

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=sanapp;Username=test;Password=test")
            .Options;
        return new AppDbContext(options);
    }
}
