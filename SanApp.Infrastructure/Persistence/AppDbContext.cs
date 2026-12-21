using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Users;
using SanApp.Domain.Vehicles;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.MedicalDevices;

namespace SanApp.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<SanAppIdentityUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<ProgramUser> ProgramUsers => Set<ProgramUser>();

    public DbSet<UserInvitation> UserInvitations => Set<UserInvitation>();

    public DbSet<Role> ProgramRoles => Set<Role>();

    public DbSet<RolePermissionGrant> RolePermissionGrants => Set<RolePermissionGrant>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<ProgramUserRole> ProgramUserRoles => Set<ProgramUserRole>();

    public DbSet<MedicalDevice> MedicalDevices => Set<MedicalDevice>();

    public DbSet<MedicalDeviceCategory> MedicalDeviceCategories => Set<MedicalDeviceCategory>();

    public DbSet<DeviceInspection> DeviceInspections => Set<DeviceInspection>();

    public DbSet<MedicalDeviceSettings> MedicalDeviceSettings => Set<MedicalDeviceSettings>();

    public DbSet<MedicalDeviceStatusSyncState> MedicalDeviceStatusSyncStates => Set<MedicalDeviceStatusSyncState>();

    public DbSet<MedicalDeviceNotificationTransition> MedicalDeviceNotificationTransitions =>
        Set<MedicalDeviceNotificationTransition>();

    public DbSet<MedicalDeviceNotificationDelivery> MedicalDeviceNotificationDeliveries =>
        Set<MedicalDeviceNotificationDelivery>();

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();

    public DbSet<VehicleMaintenanceRecord> VehicleMaintenanceRecords => Set<VehicleMaintenanceRecord>();

    public DbSet<VehicleMileageEntry> VehicleMileageEntries => Set<VehicleMileageEntry>();

    public DbSet<VehicleTripRecord> VehicleTripRecords => Set<VehicleTripRecord>();

    public DbSet<VehicleSettings> VehicleSettings => Set<VehicleSettings>();

    public DbSet<PasswordResetRateLimitHit> PasswordResetRateLimitHits => Set<PasswordResetRateLimitHit>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        await RecordMedicalDeviceNotificationTransitionsAsync(cancellationToken).ConfigureAwait(false);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
    }

    private async Task RecordMedicalDeviceNotificationTransitionsAsync(CancellationToken cancellationToken)
    {
        var changes = ChangeTracker.Entries<MedicalDevice>()
            .Where(entry => entry.State == EntityState.Added || entry.Property(device => device.Status).IsModified)
            .Select(entry => new
            {
                entry.Entity,
                PreviousStatus = entry.State == EntityState.Added
                    ? (DeviceStatus?)null
                    : entry.Property(device => device.Status).OriginalValue
            })
            .Where(change => change.PreviousStatus != change.Entity.Status)
            .ToArray();
        if (changes.Length == 0)
        {
            return;
        }

        var deviceIds = changes.Select(change => change.Entity.Id).ToHashSet();
        var currentTransitions = await MedicalDeviceNotificationTransitions
            .Where(transition => transition.IsCurrent)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var transition in currentTransitions.Where(transition => deviceIds.Contains(transition.DeviceId)))
        {
            transition.MarkNotCurrent();
        }

        var newTransitions = new List<MedicalDeviceNotificationTransition>();
        foreach (var change in changes.Where(change => IsNotificationStatus(change.Entity.Status)))
        {
            var transition = new MedicalDeviceNotificationTransition(
                Guid.NewGuid(),
                change.Entity.Id,
                change.Entity.InventoryNumber.Value,
                change.Entity.Status,
                change.Entity.NextInspectionDueDate,
                DateTimeOffset.UtcNow);
            newTransitions.Add(transition);
        }

        if (newTransitions.Count == 0)
        {
            return;
        }

        var recipients = await MedicalDeviceNotificationRecipientResolver
            .GetActiveRecipientsAsync(this, cancellationToken)
            .ConfigureAwait(false);
        MedicalDeviceNotificationTransitions.AddRange(newTransitions);
        var deliveries = newTransitions.SelectMany(transition => recipients.Select(recipient =>
            new MedicalDeviceNotificationDelivery(
                Guid.NewGuid(),
                transition.Id,
                recipient.Id,
                DateTimeOffset.UtcNow)));
        MedicalDeviceNotificationDeliveries.AddRange(deliveries);
    }

    private static bool IsNotificationStatus(DeviceStatus status) =>
        status is DeviceStatus.DueSoon or DeviceStatus.Overdue;
}
