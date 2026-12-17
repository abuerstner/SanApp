using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleMileageEntryConfiguration : IEntityTypeConfiguration<VehicleMileageEntry>
{
    public void Configure(EntityTypeBuilder<VehicleMileageEntry> builder)
    {
        builder.ToTable("VehicleMileageEntries", table =>
            table.HasCheckConstraint("CK_VehicleMileageEntries_Mileage_NonNegative", "\"Mileage\" >= 0"));
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.VehicleId)
            .HasConversion(id => id.Value, value => new VehicleId(value))
            .IsRequired();
        builder.Property(entry => entry.RecordedDate).IsRequired();
        builder.Property(entry => entry.Mileage).IsRequired();
        builder.HasIndex(entry => new { entry.VehicleId, entry.RecordedDate })
            .HasDatabaseName("IX_VehicleMileageEntries_VehicleId_RecordedDate");
    }
}