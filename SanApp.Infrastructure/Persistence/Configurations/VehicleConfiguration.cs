using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles", table =>
        {
            table.HasCheckConstraint("CK_Vehicles_CurrentMileage_NonNegative", "\"CurrentMileage\" >= 0");
            table.HasCheckConstraint(
                "CK_Vehicles_YearOfManufactureOrRegistration_Valid",
                "\"YearOfManufactureOrRegistration\" >= 1886");
        });
        builder.HasKey(vehicle => vehicle.Id);
        builder.Property(vehicle => vehicle.Id)
            .HasConversion(id => id.Value, value => new VehicleId(value))
            .ValueGeneratedNever();
        builder.Property(vehicle => vehicle.LicensePlate).HasMaxLength(30).IsRequired();
        builder.Property(vehicle => vehicle.NormalizedLicensePlate).HasMaxLength(30).IsRequired();
        builder.Property(vehicle => vehicle.RadioCallSign).HasMaxLength(100).IsRequired();
        builder.Property(vehicle => vehicle.VehicleTypeId)
            .HasConversion(id => id.Value, value => new VehicleTypeId(value))
            .IsRequired();
        builder.Property(vehicle => vehicle.Manufacturer).HasMaxLength(150).IsRequired();
        builder.Property(vehicle => vehicle.Model).HasMaxLength(150).IsRequired();
        builder.Property(vehicle => vehicle.YearOfManufactureOrRegistration).IsRequired();
        builder.Property(vehicle => vehicle.CurrentMileage).IsRequired();
        builder.Property(vehicle => vehicle.NextTechnicalInspectionDueDate).IsRequired();
        builder.Property(vehicle => vehicle.NextMaintenanceDueDate);
        builder.Property(vehicle => vehicle.Status).HasConversion<string>().IsRequired();
        builder.Property(vehicle => vehicle.IsManuallyLocked).IsRequired();
        builder.Property(vehicle => vehicle.ManualLockReason).HasMaxLength(500);
        builder.Property(vehicle => vehicle.IsDecommissioned).IsRequired();
        builder.Property(vehicle => vehicle.DecommissionReason).HasMaxLength(500);
        builder.Property(vehicle => vehicle.ImageData).HasColumnType("bytea");
        builder.Property(vehicle => vehicle.ImageContentType).HasMaxLength(100);
        builder.HasIndex(vehicle => vehicle.NormalizedLicensePlate)
            .IsUnique()
            .HasDatabaseName("IX_Vehicles_NormalizedLicensePlate");
        builder.HasOne(vehicle => vehicle.VehicleType)
            .WithMany()
            .HasForeignKey(vehicle => vehicle.VehicleTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(vehicle => vehicle.VehicleType).IsRequired();
        builder.HasMany(vehicle => vehicle.MaintenanceRecords)
            .WithOne()
            .HasForeignKey(record => record.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(vehicle => vehicle.MaintenanceRecords).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(vehicle => vehicle.MileageReadings)
            .WithOne()
            .HasForeignKey(reading => reading.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(vehicle => vehicle.MileageReadings).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(vehicle => vehicle.TripRecords)
            .WithOne()
            .HasForeignKey(record => record.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(vehicle => vehicle.TripRecords).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}