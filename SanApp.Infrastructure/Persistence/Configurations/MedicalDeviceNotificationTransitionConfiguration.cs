using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceNotificationTransitionConfiguration
    : IEntityTypeConfiguration<MedicalDeviceNotificationTransition>
{
    public void Configure(EntityTypeBuilder<MedicalDeviceNotificationTransition> builder)
    {
        builder.ToTable("MedicalDeviceNotificationTransitions");
        builder.HasKey(transition => transition.Id);
        builder.Property(transition => transition.Id).ValueGeneratedNever();
        builder.Property(transition => transition.DeviceId)
            .HasConversion(id => id.Value, value => new MedicalDeviceId(value))
            .IsRequired();
        builder.Property(transition => transition.InventoryNumber).HasMaxLength(100).IsRequired();
        builder.Property(transition => transition.Status).HasConversion<string>().IsRequired();
        builder.Property(transition => transition.NextInspectionDueDate).IsRequired();
        builder.Property(transition => transition.OccurredAtUtc).IsRequired();
        builder.Property(transition => transition.IsCurrent).IsRequired();
        builder.HasOne<MedicalDevice>()
            .WithMany()
            .HasForeignKey(transition => transition.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(transition => transition.DeviceId)
            .HasFilter("\"IsCurrent\" = TRUE");
    }
}