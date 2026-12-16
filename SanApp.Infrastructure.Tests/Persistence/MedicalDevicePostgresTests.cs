using System.Data;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Email;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Events;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.MedicalDevices;
using SanApp.Infrastructure.Persistence;
using SanApp.Infrastructure.Persistence.Repositories;
using SanApp.Infrastructure.Persistence.Specifications;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class MedicalDevicePostgresTests
{
    private static readonly ConcurrentDictionary<string, MedicalDeviceCategory> TestCategories = new(StringComparer.OrdinalIgnoreCase);
    [Fact]
    public async Task Migration_initializes_settings_and_inventory_sequence_is_unique_and_preserves_existing_numbers()
    {
        var connectionString = Environment.GetEnvironmentVariable("SANAPP_TEST_POSTGRES_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Skip("Set SANAPP_TEST_POSTGRES_CONNECTION to a disposable PostgreSQL server to run this integration test.");
        }

        var token = TestContext.Current.CancellationToken;
        var adminString = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres" };
        var databaseName = $"sanapp_device_it_{Guid.NewGuid():N}";
        await using var admin = new NpgsqlConnection(adminString.ConnectionString);
        await admin.OpenAsync(token);
        await using (var create = admin.CreateCommand())
        {
            create.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await create.ExecuteNonQueryAsync(token);
        }

        try
        {
            var databaseString = new NpgsqlConnectionStringBuilder(adminString.ConnectionString) { Database = databaseName };
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(databaseString.ConnectionString).Options;
            await using (var setup = new AppDbContext(options))
            {
                await setup.Database.MigrateAsync("20261210163102_AddNormalizedMedicalDeviceSearchFields", token);
                var legacyDeviceId = Guid.NewGuid();
                await setup.Database.ExecuteSqlAsync($"""
                    INSERT INTO "MedicalDevices" (
                        "Id", "InventoryNumber", "NormalizedInventoryNumber", "SerialNumber", "Manufacturer", "Model",
                        "Category", "AcquisitionOrCommissioningDate", "LocationAssignmentType", "LocationLabel",
                        "LocationReference", "InspectionIntervalMonths", "NextInspectionDueDate", "Status",
                        "IsManuallyLocked", "IsInspectionLocked", "IsDecommissioned", "NormalizedCategory",
                        "NormalizedLocationLabel", "NormalizedManufacturer", "NormalizedModel", "NormalizedSerialNumber")
                    VALUES (
                        {legacyDeviceId}, 'MED-000007', 'MED-000007', 'SER-LEGACY', 'Hersteller', 'Modell',
                        'Defibrillator', DATE '2024-01-01', 'FreeText', 'Lager', NULL, 12, DATE '2027-01-01',
                        'Operational', FALSE, FALSE, FALSE, 'DEFIBRILLATOR', 'LAGER', 'HERSTELLER', 'MODELL', 'SER-LEGACY')
                    """, token);
                await setup.Database.MigrateAsync(token);
                var settings = await setup.MedicalDeviceSettings.SingleAsync(token);
                Assert.Equal(2, settings.WarningMonths);
                Assert.Equal(12, settings.DefaultInspectionIntervalMonths);
                var vehicleSettings = await setup.VehicleSettings.SingleAsync(token);
                Assert.Equal(2, vehicleSettings.WarningMonths);
                var vehicleTypeNames = await setup.VehicleTypes.OrderBy(type => type.Name)
                    .Select(type => type.Name)
                    .ToArrayAsync(token);
                Assert.Equal(["KTW", "Mannschaftstransportwagen", "NEF", "NotfallKTW", "RTW"], vehicleTypeNames);
                Assert.Equal(0, await setup.VehicleMaintenanceRecords.CountAsync(token));
                Assert.Equal(0, await setup.VehicleMileageEntries.CountAsync(token));
                var migratedDevice = await setup.MedicalDevices.Include(device => device.Category)
                    .SingleAsync(device => device.Id == new MedicalDeviceId(legacyDeviceId), token);
                Assert.Equal("MED-000007", migratedDevice.InventoryNumber.Value);
                Assert.Equal("Defibrillator", migratedDevice.Category.Name);
                Assert.True(migratedDevice.Category.IsActive);
            }

            await using var first = new AppDbContext(options);
            await using var second = new AppDbContext(options);
            var generatedNumbers = await Task.WhenAll(
                new PostgresMedicalDeviceInventoryNumberGenerator(first).GenerateNextAsync(token),
                new PostgresMedicalDeviceInventoryNumberGenerator(second).GenerateNextAsync(token));
            Assert.Equal(["MED-000008", "MED-000009"], generatedNumbers.Order(StringComparer.Ordinal).ToArray());

            first.MedicalDevices.Add(CreateDevice("MED 001"));
            second.MedicalDevices.Add(CreateDevice("med 001"));
            var results = await Task.WhenAll(TrySave(first, token), TrySave(second, token));

            Assert.Single(results, result => result is null);
            var exception = Assert.IsType<DbUpdateException>(Assert.Single(results, result => result is not null));
            var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException.SqlState);
            Assert.Equal("IX_MedicalDevices_NormalizedInventoryNumber", postgresException.ConstraintName);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var drop = admin.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)";
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Status_synchronizer_refreshes_cache_when_the_berlin_day_or_warning_period_changes()
    {
        var connectionString = Environment.GetEnvironmentVariable("SANAPP_TEST_POSTGRES_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Skip("Set SANAPP_TEST_POSTGRES_CONNECTION to a disposable PostgreSQL server to run this integration test.");
        }

        var token = TestContext.Current.CancellationToken;
        var adminString = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres" };
        var databaseName = $"sanapp_device_sync_it_{Guid.NewGuid():N}";
        await using var admin = new NpgsqlConnection(adminString.ConnectionString);
        await admin.OpenAsync(token);
        await using (var create = admin.CreateCommand())
        {
            create.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await create.ExecuteNonQueryAsync(token);
        }

        try
        {
            var databaseString = new NpgsqlConnectionStringBuilder(adminString.ConnectionString) { Database = databaseName };
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(databaseString.ConnectionString).Options;
            var currentDate = new BerlinMedicalDeviceClock(TimeProvider.System).GetCurrentDate();
            var dueDate = currentDate.AddDays(1);
            var formattedDueDate = dueDate.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
            await using (var setup = new AppDbContext(options))
            {
                await setup.Database.MigrateAsync(token);
                var settings = await setup.MedicalDeviceSettings.SingleAsync(token);
                Assert.True(settings.Update(0, 12));
                AddNotificationRecipient(setup, "admin-device@example.test", true);
                AddNotificationRecipient(setup, "staff-device@example.test", false);
                AddAdditionalRecipientAssignments(setup);
                await setup.SaveChangesAsync(token);
                setup.MedicalDevices.Add(CreateDevice(dueDate, currentDate, 0));
                await setup.SaveChangesAsync(token);
            }

            var clock = new FixedMedicalDeviceClock(currentDate);
            await SynchronizeInTransactionAsync(options, clock, token);
            await using (var afterInitialSync = new AppDbContext(options))
            {
                Assert.Equal(DeviceStatus.Operational, (await afterInitialSync.MedicalDevices.SingleAsync(token)).Status);
            }

            await using (var rolledBackCreation = new AppDbContext(options))
            await using (var transaction = await rolledBackCreation.Database.BeginTransactionAsync(token))
            {
                rolledBackCreation.MedicalDevices.Add(CreateDevice("MED-ROLLBACK"));
                await rolledBackCreation.SaveChangesAsync(token);
                Assert.Single(await rolledBackCreation.MedicalDeviceNotificationTransitions.ToListAsync(token));
                Assert.Equal(2, await rolledBackCreation.MedicalDeviceNotificationDeliveries.CountAsync(token));
                await transaction.RollbackAsync(token);
            }

            await using (var afterRollback = new AppDbContext(options))
            {
                Assert.Single(await afterRollback.MedicalDevices.ToListAsync(token));
                Assert.Empty(await afterRollback.MedicalDeviceNotificationTransitions.ToListAsync(token));
                Assert.Empty(await afterRollback.MedicalDeviceNotificationDeliveries.ToListAsync(token));
            }

            var settingsResult = await UpdateSettingsAsync(
                options,
                clock,
                new UpdateMedicalDeviceWarningSettingsCommand(1, 12),
                token);
            Assert.True(settingsResult.IsSuccess);

            await using (var afterSettingsChange = new AppDbContext(options))
            {
                Assert.Equal(DeviceStatus.DueSoon, (await afterSettingsChange.MedicalDevices.SingleAsync(token)).Status);
                Assert.Single(await afterSettingsChange.MedicalDeviceNotificationTransitions
                    .Where(transition => transition.IsCurrent)
                    .ToListAsync(token));
                Assert.Equal(2, await afterSettingsChange.MedicalDeviceNotificationDeliveries.CountAsync(token));
            }

            var emailSender = new Mock<IEmailSender>();
            emailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Success());
            var successfulClaims = await Task.WhenAll(
                CreateProcessor(options, emailSender.Object).ProcessPendingAsync(token),
                CreateProcessor(options, emailSender.Object).ProcessPendingAsync(token));
            Assert.Equal(2, successfulClaims.Sum());
            emailSender.Verify(sender => sender.SendAsync(
                It.Is<EmailMessage>(message => message.Subject == "Fälligkeitswarnung für ein medizinisches Gerät"
                    && message.TextBody.Contains("MED-SYNC-001")
                    && message.TextBody.Contains("bald fällig")
                    && message.TextBody.Contains(formattedDueDate)),
                It.IsAny<CancellationToken>()), Times.Exactly(2));
            await using (var afterDelivery = new AppDbContext(options))
            {
                Assert.Equal(2, await afterDelivery.MedicalDeviceNotificationDeliveries
                    .CountAsync(delivery => delivery.SentAtUtc != null, token));
            }

            await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(0, 12), token);
            await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(1, 12), token);
            await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(0, 12), token);
            var staleEmailSender = new Mock<IEmailSender>();
            staleEmailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Success());
            Assert.Equal(2, await CreateProcessor(options, staleEmailSender.Object).ProcessPendingAsync(token));
            staleEmailSender.Verify(sender => sender.SendAsync(
                It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
            await using (var afterStaleDeliveries = new AppDbContext(options))
            {
                Assert.Equal(2, await afterStaleDeliveries.MedicalDeviceNotificationDeliveries
                    .CountAsync(delivery => delivery.DiscardedAtUtc != null, token));
            }

            await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(1, 12), token);
            var failingEmailSender = new Mock<IEmailSender>();
            failingEmailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Failure(new ResultError(
                    "Email.DeliveryFailed", "Die E-Mail konnte nicht zugestellt werden.", ResultErrorType.Unavailable)));
            Assert.Equal(2, await CreateProcessor(options, failingEmailSender.Object).ProcessPendingAsync(token));
            await using (var afterRetrySchedule = new AppDbContext(options))
            {
                var retryDeliveries = await afterRetrySchedule.MedicalDeviceNotificationDeliveries
                    .Where(delivery => delivery.AttemptCount > 0)
                    .ToListAsync(token);
                Assert.Equal(2, retryDeliveries.Count);
                Assert.All(retryDeliveries, delivery =>
                {
                    Assert.Equal(1, delivery.AttemptCount);
                    Assert.Null(delivery.SentAtUtc);
                    Assert.Null(delivery.ClaimId);
                    Assert.True(delivery.NextAttemptAtUtc > DateTimeOffset.UtcNow);
                    Assert.Equal("Email.DeliveryFailed", delivery.LastError);
                });
            }

            await using (var retryPreparation = new AppDbContext(options))
            {
                var expiredAt = DateTimeOffset.UtcNow.AddMinutes(-5);
                await retryPreparation.Database.ExecuteSqlAsync($"""
                    UPDATE "MedicalDeviceNotificationDeliveries"
                    SET "NextAttemptAtUtc" = {expiredAt},
                        "LeaseExpiresAtUtc" = {expiredAt},
                        "ClaimId" = {Guid.NewGuid()}
                    WHERE "AttemptCount" > 0 AND "SentAtUtc" IS NULL AND "DiscardedAtUtc" IS NULL
                    """, token);
            }

            var retryEmailSender = new Mock<IEmailSender>();
            retryEmailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Success());
            Assert.Equal(2, await CreateProcessor(options, retryEmailSender.Object).ProcessPendingAsync(token));
            await using (var afterRetryDelivery = new AppDbContext(options))
            {
                Assert.Equal(2, await afterRetryDelivery.MedicalDeviceNotificationDeliveries
                    .CountAsync(delivery => delivery.AttemptCount == 1 && delivery.SentAtUtc != null, token));
            }

            Assert.True((await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(0, 12), token)).IsSuccess);
            Assert.True((await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(1, 12), token)).IsSuccess);
            var expiringClock = new ExpiringLeaseTimeProvider(DateTimeOffset.UtcNow.AddSeconds(1));
            var expiredClaimSender = new Mock<IEmailSender>();
            expiredClaimSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Success());
            await CreateProcessor(options, expiredClaimSender.Object, expiringClock).ProcessPendingAsync(token);
            expiredClaimSender.Verify(sender => sender.SendAsync(
                It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
            await using (var afterExpiredClaim = new AppDbContext(options))
            {
                var currentTransition = await afterExpiredClaim.MedicalDeviceNotificationTransitions
                    .SingleAsync(transition => transition.IsCurrent, token);
                var deliveries = await afterExpiredClaim.MedicalDeviceNotificationDeliveries
                    .Where(delivery => delivery.TransitionId == currentTransition.Id)
                    .ToListAsync(token);
                Assert.Equal(2, deliveries.Count);
                Assert.All(deliveries, delivery =>
                {
                    Assert.NotNull(delivery.SentAtUtc);
                    Assert.Null(delivery.DiscardedAtUtc);
                });
            }

            Assert.True((await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(0, 12), token)).IsSuccess);
            Assert.True((await UpdateSettingsAsync(options, clock, new UpdateMedicalDeviceWarningSettingsCommand(1, 12), token)).IsSuccess);
            await using (var revokePermission = new AppDbContext(options))
            {
                var staffRoles = await revokePermission.ProgramRoles.Include(role => role.PermissionGrants)
                    .Where(role => role.Name == "Test Gerätehinweise" || role.Name == "Weitere Gerätehinweise")
                    .ToListAsync(token);
                Assert.Equal(2, staffRoles.Count);
                foreach (var role in staffRoles)
                {
                    Assert.True(role.RevokePermission(
                        PermissionKey.FromStoredValue(PermissionCatalog.MedicalDevicesNotifications), DateTimeOffset.UtcNow));
                }
                await revokePermission.SaveChangesAsync(token);
            }

            var revokedPermissionSender = new Mock<IEmailSender>();
            revokedPermissionSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(OperationResult.Success());
            Assert.Equal(2, await CreateProcessor(options, revokedPermissionSender.Object).ProcessPendingAsync(token));
            revokedPermissionSender.Verify(sender => sender.SendAsync(
                It.Is<EmailMessage>(message => message.Recipient == "admin-device@example.test"),
                It.IsAny<CancellationToken>()), Times.Once);
            revokedPermissionSender.Verify(sender => sender.SendAsync(
                It.Is<EmailMessage>(message => message.Recipient == "staff-device@example.test"),
                It.IsAny<CancellationToken>()), Times.Never);

            var concurrentSettingsCommands = new[]
            {
                new UpdateMedicalDeviceWarningSettingsCommand(0, 12),
                new UpdateMedicalDeviceWarningSettingsCommand(1, 18)
            };
            var concurrentSettingsResults = await Task.WhenAll(concurrentSettingsCommands.Select(command =>
                UpdateSettingsAsync(options, clock, command, token)));
            for (var index = 0; index < concurrentSettingsResults.Length; index++)
            {
                if (concurrentSettingsResults[index].IsSuccess)
                {
                    continue;
                }

                Assert.Contains(concurrentSettingsResults[index].Errors, error => error.Code == "Common.ConcurrentChange");
                Assert.True((await UpdateSettingsAsync(options, clock, concurrentSettingsCommands[index], token)).IsSuccess);
            }

            await using (var afterConcurrentSettingsUpdates = new AppDbContext(options))
            {
                var settings = await afterConcurrentSettingsUpdates.MedicalDeviceSettings.SingleAsync(token);
                var state = await afterConcurrentSettingsUpdates.MedicalDeviceStatusSyncStates.SingleAsync(token);
                var device = await afterConcurrentSettingsUpdates.MedicalDevices.SingleAsync(token);
                Assert.Equal(settings.WarningMonths, state.WarningMonths);
                Assert.Equal(device.CalculateStatus(currentDate, settings.WarningMonths), device.Status);
            }

            clock.CurrentDate = dueDate;
            await SynchronizeInTransactionAsync(options, clock, token);
            await using (var afterDueDate = new AppDbContext(options))
            {
                Assert.Equal(DeviceStatus.Overdue, (await afterDueDate.MedicalDevices.SingleAsync(token)).Status);
                var state = await afterDueDate.MedicalDeviceStatusSyncStates.SingleAsync(token);
                var settings = await afterDueDate.MedicalDeviceSettings.SingleAsync(token);
                Assert.Equal(dueDate, state.LastSynchronizedDate);
                Assert.Equal(settings.WarningMonths, state.WarningMonths);
            }

            var inspectionCommands = new[]
            {
                new RecordDeviceInspectionCommand(
                    await FindMedicalDeviceIdAsync(options, token),
                    dueDate,
                    "Prüfstelle A",
                    InspectionOutcome.Passed,
                    "Sichtprüfung A"),
                new RecordDeviceInspectionCommand(
                    await FindMedicalDeviceIdAsync(options, token),
                    dueDate,
                    "Prüfstelle B",
                    InspectionOutcome.Passed,
                    "Sichtprüfung B")
            };
            var inspectionResults = await Task.WhenAll(inspectionCommands.Select(command =>
                RecordInspectionAsync(options, clock, command, token)));
            for (var index = 0; index < inspectionResults.Length; index++)
            {
                if (inspectionResults[index].IsSuccess)
                {
                    continue;
                }

                Assert.Contains(inspectionResults[index].Errors, error => error.Code == "Common.ConcurrentChange");
                Assert.True((await RecordInspectionAsync(options, clock, inspectionCommands[index], token)).IsSuccess);
            }

            await using (var afterConcurrentInspections = new AppDbContext(options))
            {
                var inspections = await afterConcurrentInspections.DeviceInspections
                    .OrderBy(inspection => inspection.Sequence)
                    .ToListAsync(token);
                Assert.Equal(2, inspections.Count);
                Assert.Equal(new[] { 1, 2 }, inspections.Select(inspection => inspection.Sequence));
                Assert.All(inspections, inspection => Assert.Equal(dueDate, inspection.InspectionDate));
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var drop = admin.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)";
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private static async Task SynchronizeInTransactionAsync(
        DbContextOptions<AppDbContext> options,
        FixedMedicalDeviceClock clock,
        CancellationToken token)
    {
        await using var dbContext = new AppDbContext(options);
        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, token);
        var synchronization = await CreateSynchronizer(dbContext, clock).SynchronizeAsync(token);
        Assert.True(synchronization.IsSuccess);
        await transaction.CommitAsync(token);
    }

    private static MedicalDeviceStatusSynchronizer CreateSynchronizer(
        AppDbContext dbContext,
        FixedMedicalDeviceClock clock) =>
        new(dbContext, clock, new PostgresMedicalDeviceSynchronizationLock(dbContext));

    private static async Task<Guid> FindMedicalDeviceIdAsync(
        DbContextOptions<AppDbContext> options,
        CancellationToken token)
    {
        await using var dbContext = new AppDbContext(options);
        return (await dbContext.MedicalDevices.SingleAsync(token)).Id.Value;
    }

    private static async Task<OperationResult> RecordInspectionAsync(
        DbContextOptions<AppDbContext> options,
        FixedMedicalDeviceClock clock,
        RecordDeviceInspectionCommand command,
        CancellationToken token)
    {
        await using var dbContext = new AppDbContext(options);
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesInspect, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var eventDispatcher = new Mock<IDomainEventDispatcher>();
        eventDispatcher.Setup(dispatcher => dispatcher.DispatchAsync(
                It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var repository = new EfRepository<MedicalDevice>(dbContext, new SpecificationEvaluator());
        var settingsRepository = new EfRepository<MedicalDeviceSettings>(dbContext, new SpecificationEvaluator());
        var unitOfWork = new EfUnitOfWork(dbContext, eventDispatcher.Object);
        var handler = new RecordDeviceInspectionCommandHandler(
            authorization.Object,
            repository,
            settingsRepository,
            unitOfWork,
            clock,
            CreateSynchronizer(dbContext, clock));

        return await handler.Handle(command, token);
    }

    private static async Task<OperationResult<MedicalDeviceWarningSettingsResult>> UpdateSettingsAsync(
        DbContextOptions<AppDbContext> options,
        FixedMedicalDeviceClock clock,
        UpdateMedicalDeviceWarningSettingsCommand command,
        CancellationToken token)
    {
        await using var dbContext = new AppDbContext(options);
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.MedicalDevicesConfigure, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var eventDispatcher = new Mock<IDomainEventDispatcher>();
        eventDispatcher.Setup(dispatcher => dispatcher.DispatchAsync(
                It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var repository = new EfRepository<MedicalDeviceSettings>(dbContext, new SpecificationEvaluator());
        var unitOfWork = new EfUnitOfWork(dbContext, eventDispatcher.Object);
        var handler = new UpdateMedicalDeviceWarningSettingsCommandHandler(
            authorization.Object,
            repository,
            unitOfWork,
            CreateSynchronizer(dbContext, clock));

        return await handler.Handle(command, token);
    }

    private static async Task<Exception?> TrySave(AppDbContext context, CancellationToken token)
    {
        try
        {
            await context.SaveChangesAsync(token);
            return null;
        }
        catch (DbUpdateException exception)
        {
            return exception;
        }
    }

    private static MedicalDevice CreateDevice(string inventory)
    {
        Assert.True(InventoryNumber.TryCreate(inventory, out var number));
        Assert.True(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Lager", null, out var location));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(), number, "SER-001", "Hersteller", "Modell", CreateCategory("Kategorie"),
            new DateOnly(2024, 1, 1), location, new InspectionInterval(12), new DateOnly(2027, 1, 1),
            new DateOnly(2026, 12, 1), 2, out var device));
        return Assert.IsType<MedicalDevice>(device);
    }

    private static MedicalDevice CreateDevice(DateOnly dueDate, DateOnly currentDate, int warningMonths)
    {
        Assert.True(InventoryNumber.TryCreate("MED-SYNC-001", out var number));
        Assert.True(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "Lager", null, out var location));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(), number, "SER-SYNC-001", "Hersteller", "Modell", CreateCategory("Kategorie"),
            new DateOnly(2024, 1, 1), location, new InspectionInterval(12), dueDate,
            currentDate, warningMonths, out var device));
        return Assert.IsType<MedicalDevice>(device);
    }

    private static MedicalDeviceCategory CreateCategory(string name) => TestCategories.GetOrAdd(name, value =>
    {
        Assert.True(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), value, out var category));
        return category!;
    });

    private static void AddNotificationRecipient(AppDbContext dbContext, string email, bool isAdministrator)
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var identityId = Guid.NewGuid();
        var programUserId = ProgramUserId.New();
        Assert.True(EmailAddress.TryCreate(email, out var address));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            programUserId, address, "Test", "Empfänger", identityId, now, out var programUser));
        var identityUser = new SanAppIdentityUser
        {
            Id = identityId,
            ProgramUserId = programUserId.Value,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
        Assert.True(Role.TryCreate(RoleId.New(), isAdministrator ? "Test Administrator" : "Test Gerätehinweise", isAdministrator, now, out var role));
        if (!isAdministrator)
        {
            role!.GrantPermission(
                PermissionKey.FromStoredValue(PermissionCatalog.MedicalDevicesNotifications),
                now);
        }

        dbContext.Users.Add(identityUser);
        dbContext.ProgramUsers.Add(Assert.IsType<ProgramUser>(programUser));
        dbContext.ProgramRoles.Add(Assert.IsType<Role>(role));
        dbContext.ProgramUserRoles.Add(new ProgramUserRole(programUserId, role.Id, now, null));
    }

    private static MedicalDeviceNotificationDeliveryProcessor CreateProcessor(
        DbContextOptions<AppDbContext> options,
        IEmailSender emailSender,
        TimeProvider? timeProvider = null) =>
        new(
            new TestDbContextFactory(options),
            emailSender,
            timeProvider ?? TimeProvider.System,
            new Mock<ILogger<MedicalDeviceNotificationDeliveryProcessor>>().Object);

    private static void AddAdditionalRecipientAssignments(AppDbContext dbContext)
    {
        var now = DateTimeOffset.UtcNow;
        var staff = dbContext.ProgramUsers.Local.Single(user => user.Email.Value == "staff-device@example.test");
        var staffRole = dbContext.ProgramRoles.Local.Single(role => role.Name == "Test Gerätehinweise");
        Assert.True(Role.TryCreate(RoleId.New(), "Weitere Gerätehinweise", false, now, out var additionalRole));
        Assert.True(additionalRole!.GrantPermission(
            PermissionKey.FromStoredValue(PermissionCatalog.MedicalDevicesNotifications), now));
        dbContext.ProgramRoles.Add(additionalRole);
        dbContext.ProgramUserRoles.Add(new ProgramUserRole(staff.Id, additionalRole.Id, now, null));

        var identityId = Guid.NewGuid();
        var lockedUserId = ProgramUserId.New();
        Assert.True(EmailAddress.TryCreate("locked-device@example.test", out var email));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            lockedUserId, email, "Test", "Gesperrt", identityId, now, out var lockedUser));
        Assert.True(lockedUser!.Lock(now));
        dbContext.Users.Add(new SanAppIdentityUser
        {
            Id = identityId,
            ProgramUserId = lockedUserId.Value,
            UserName = email!.Value,
            NormalizedUserName = email.Value.ToUpperInvariant(),
            Email = email.Value,
            NormalizedEmail = email.Value.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        });
        dbContext.ProgramUsers.Add(lockedUser);
        dbContext.ProgramUserRoles.Add(new ProgramUserRole(lockedUserId, staffRole.Id, now, null));
    }

    private sealed class ExpiringLeaseTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private int _calls;

        public override DateTimeOffset GetUtcNow() =>
            Interlocked.Increment(ref _calls) == 1 ? start : start.AddMinutes(3);
    }

    private sealed class FixedMedicalDeviceClock(DateOnly currentDate) : IMedicalDeviceClock
    {
        public DateOnly CurrentDate { get; set; } = currentDate;

        public DateOnly GetCurrentDate() => CurrentDate;
    }

    private sealed class TestDbContextFactory(DbContextOptions<AppDbContext> options)
        : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }
}