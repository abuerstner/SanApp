using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class DeviceInspectionConfiguration : IEntityTypeConfiguration<DeviceInspection>
{
    public void Configure(EntityTypeBuilder<DeviceInspection> builder)
    {
        builder.ToTable("DeviceInspections");
        builder.HasKey(inspection => inspection.Id);
        builder.Property(inspection => inspection.Id).ValueGeneratedNever();
        builder.Property(inspection => inspection.MedicalDeviceId)
            .HasConversion(id => id.Value, value => new MedicalDeviceId(value))
            .IsRequired();
        builder.Property(inspection => inspection.Sequence).IsRequired();
        builder.Property(inspection => inspection.InspectionDate).IsRequired();
        builder.Property(inspection => inspection.InspectorOrOrganization).HasMaxLength(200).IsRequired();
        builder.Property(inspection => inspection.Outcome).HasConversion<string>().IsRequired();
        builder.Property(inspection => inspection.InspectionTypeAndNotes).HasMaxLength(1000).IsRequired();
        builder.Property(inspection => inspection.NextInspectionDueDate).IsRequired();
        builder.HasIndex(inspection => new { inspection.MedicalDeviceId, inspection.InspectionDate });
        builder.HasIndex(inspection => new { inspection.MedicalDeviceId, inspection.Sequence }).IsUnique();
    }
}