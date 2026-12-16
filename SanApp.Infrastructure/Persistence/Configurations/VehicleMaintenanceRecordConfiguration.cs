using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleMaintenanceRecordConfiguration : IEntityTypeConfiguration<VehicleMaintenanceRecord>
{
    public void Configure(EntityTypeBuilder<VehicleMaintenanceRecord> builder)
    {
        builder.ToTable("VehicleMaintenanceRecords", table =>
            table.HasCheckConstraint("CK_VehicleMaintenanceRecords_MileageAtRecord_NonNegative", "\"MileageAtRecord\" >= 0"));
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).ValueGeneratedNever();
        builder.Property(record => record.VehicleId)
            .HasConversion(id => id.Value, value => new VehicleId(value))
            .IsRequired();
        builder.Property(record => record.Type).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(record => record.PerformedDate).IsRequired();
        builder.Property(record => record.Workshop).HasMaxLength(200).IsRequired();
        builder.Property(record => record.MileageAtRecord).IsRequired();
        builder.Property(record => record.OutcomeAndNotes).HasMaxLength(2000).IsRequired();
        builder.Property(record => record.NextDueDate);
        builder.HasIndex(record => new { record.VehicleId, record.PerformedDate })
            .HasDatabaseName("IX_VehicleMaintenanceRecords_VehicleId_PerformedDate");
    }
}