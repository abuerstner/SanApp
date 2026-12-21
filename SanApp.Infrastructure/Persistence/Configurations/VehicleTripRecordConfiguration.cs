using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleTripRecordConfiguration : IEntityTypeConfiguration<VehicleTripRecord>
{
    public void Configure(EntityTypeBuilder<VehicleTripRecord> builder)
    {
        builder.ToTable("VehicleTripRecords", table =>
        {
            table.HasCheckConstraint("CK_VehicleTripRecords_StartMileage_NonNegative", "\"StartMileage\" >= 0");
            table.HasCheckConstraint("CK_VehicleTripRecords_EndMileage_NonNegative", "\"EndMileage\" >= 0");
            table.HasCheckConstraint("CK_VehicleTripRecords_EndAfterStart", "\"EndedAt\" > \"StartedAt\"");
        });
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).ValueGeneratedNever();
        builder.Property(record => record.VehicleId)
            .HasConversion(id => id.Value, value => new VehicleId(value))
            .IsRequired();
        builder.Property(record => record.StartedAt).HasColumnType("timestamp without time zone").IsRequired();
        builder.Property(record => record.EndedAt).HasColumnType("timestamp without time zone").IsRequired();
        builder.Property(record => record.StartMileage).IsRequired();
        builder.Property(record => record.EndMileage).IsRequired();
        builder.Property(record => record.Driver).HasMaxLength(200).IsRequired();
        builder.Property(record => record.Reason).HasMaxLength(1000).IsRequired();
        builder.HasIndex(record => new { record.VehicleId, record.StartedAt })
            .HasDatabaseName("IX_VehicleTripRecords_VehicleId_StartedAt");
    }
}