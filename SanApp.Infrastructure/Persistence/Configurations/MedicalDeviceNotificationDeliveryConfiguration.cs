using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceNotificationDeliveryConfiguration
    : IEntityTypeConfiguration<MedicalDeviceNotificationDelivery>
{
    public void Configure(EntityTypeBuilder<MedicalDeviceNotificationDelivery> builder)
    {
        builder.ToTable("MedicalDeviceNotificationDeliveries");
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Id).ValueGeneratedNever();
        builder.Property(delivery => delivery.TransitionId).IsRequired();
        builder.Property(delivery => delivery.ProgramUserId)
            .HasConversion(id => id.Value, value => new ProgramUserId(value))
            .IsRequired();
        builder.Property(delivery => delivery.AttemptCount).IsRequired();
        builder.Property(delivery => delivery.NextAttemptAtUtc).IsRequired();
        builder.Property(delivery => delivery.LeaseExpiresAtUtc);
        builder.Property(delivery => delivery.ClaimId);
        builder.Property(delivery => delivery.SentAtUtc);
        builder.Property(delivery => delivery.DiscardedAtUtc);
        builder.Property(delivery => delivery.LastError).HasMaxLength(1000);
        builder.HasOne<MedicalDeviceNotificationTransition>()
            .WithMany()
            .HasForeignKey(delivery => delivery.TransitionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(delivery => new { delivery.TransitionId, delivery.ProgramUserId })
            .IsUnique()
            .HasDatabaseName("IX_MedicalDeviceNotificationDeliveries_Transition_ProgramUser");
        builder.HasIndex(delivery => new
        {
            delivery.NextAttemptAtUtc,
            delivery.LeaseExpiresAtUtc,
            delivery.SentAtUtc,
            delivery.DiscardedAtUtc
        });
    }
}