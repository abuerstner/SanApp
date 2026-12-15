using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceStatusSyncStateConfiguration : IEntityTypeConfiguration<MedicalDeviceStatusSyncState>
{
    public void Configure(EntityTypeBuilder<MedicalDeviceStatusSyncState> builder)
    {
        builder.ToTable("MedicalDeviceStatusSyncStates", table =>
            table.HasCheckConstraint("CK_MedicalDeviceStatusSyncStates_Singleton", "\"Id\" = 1"));
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Id).ValueGeneratedNever();
        builder.Property(state => state.LastSynchronizedDate);
        builder.Property(state => state.WarningMonths);
        builder.HasData(MedicalDeviceStatusSyncState.CreateDefault());
    }
}