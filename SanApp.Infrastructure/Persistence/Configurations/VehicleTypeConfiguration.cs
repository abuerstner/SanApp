using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleTypeConfiguration : IEntityTypeConfiguration<VehicleType>
{
    public void Configure(EntityTypeBuilder<VehicleType> builder)
    {
        builder.ToTable("VehicleTypes");
        builder.HasKey(vehicleType => vehicleType.Id);
        builder.Property(vehicleType => vehicleType.Id)
            .HasConversion(id => id.Value, value => new VehicleTypeId(value))
            .ValueGeneratedNever();
        builder.Property(vehicleType => vehicleType.Name).HasMaxLength(100).IsRequired();
        builder.Property(vehicleType => vehicleType.NormalizedName).HasMaxLength(100).IsRequired();
        builder.Property(vehicleType => vehicleType.ImagePath).HasMaxLength(300);
        builder.Property(vehicleType => vehicleType.ImageContentType).HasMaxLength(100);
        builder.Property(vehicleType => vehicleType.IsActive).IsRequired();
        builder.HasIndex(vehicleType => vehicleType.NormalizedName)
            .IsUnique()
            .HasDatabaseName("IX_VehicleTypes_NormalizedName");
        builder.HasData(VehicleType.CreateDefaultTypes());
    }
}