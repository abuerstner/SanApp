using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceConfiguration : IEntityTypeConfiguration<MedicalDevice>
{
    public void Configure(EntityTypeBuilder<MedicalDevice> builder)
    {
        builder.ToTable("MedicalDevices", table => table.HasCheckConstraint(
            "CK_MedicalDevices_InspectionIntervalMonths_Positive",
            "\"InspectionIntervalMonths\" > 0"));
        builder.HasKey(device => device.Id);
        builder.Property(device => device.Id)
            .HasConversion(id => id.Value, value => new MedicalDeviceId(value))
            .ValueGeneratedNever();
        builder.Property(device => device.InventoryNumber)
            .HasConversion(number => number.Value, value => InventoryNumber.FromStoredValue(value))
            .HasColumnName("InventoryNumber")
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(device => device.NormalizedInventoryNumber)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(device => device.SerialNumber).HasMaxLength(100).IsRequired();
        builder.Property(device => device.Manufacturer).HasMaxLength(150).IsRequired();
        builder.Property(device => device.Model).HasMaxLength(150).IsRequired();
        builder.Property(device => device.CategoryId)
            .HasConversion(id => id.Value, value => new MedicalDeviceCategoryId(value))
            .HasColumnName("CategoryId")
            .IsRequired();
        builder.Property(device => device.InspectionInterval)
            .HasConversion(interval => interval.Months, months => new InspectionInterval(months))
            .HasColumnName("InspectionIntervalMonths")
            .IsRequired();
        builder.Property(device => device.Status).HasConversion<string>().IsRequired();
        builder.Property(device => device.NextInspectionDueDate).IsRequired();
        builder.Property(device => device.IsManuallyLocked).IsRequired();
        builder.Property(device => device.IsInspectionLocked).IsRequired();
        builder.Property(device => device.IsDecommissioned).IsRequired();
        builder.Property(device => device.ImageData).HasColumnType("bytea");
        builder.Property(device => device.ImageContentType).HasMaxLength(100);
        builder.HasIndex(device => device.NormalizedInventoryNumber)
            .IsUnique()
            .HasDatabaseName("IX_MedicalDevices_NormalizedInventoryNumber");
        builder.OwnsOne(device => device.LocationOrAssignment, assignment =>
        {
            assignment.Property(location => location.Type)
                .HasConversion<string>()
                .HasColumnName("LocationAssignmentType")
                .IsRequired();
            assignment.Property(location => location.Label)
                .HasColumnName("LocationLabel")
                .HasMaxLength(200)
                .IsRequired();
            assignment.Property(location => location.Reference)
                .HasColumnName("LocationReference")
                .HasMaxLength(100);
        });
        builder.Navigation(device => device.LocationOrAssignment).IsRequired();
        builder.HasOne(device => device.Category)
            .WithMany()
            .HasForeignKey(device => device.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(device => device.Category).IsRequired();
        builder.HasMany(device => device.Inspections)
            .WithOne()
            .HasForeignKey(inspection => inspection.MedicalDeviceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(device => device.Inspections).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}