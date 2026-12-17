using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceCategoryConfiguration : IEntityTypeConfiguration<MedicalDeviceCategory>
{
    public void Configure(EntityTypeBuilder<MedicalDeviceCategory> builder)
    {
        builder.ToTable("MedicalDeviceCategories");
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id)
            .HasConversion(id => id.Value, value => new MedicalDeviceCategoryId(value))
            .ValueGeneratedNever();
        builder.Property(category => category.Name).HasMaxLength(100).IsRequired();
        builder.Property(category => category.NormalizedName).HasMaxLength(100).IsRequired();
        builder.Property(category => category.ImagePath).HasMaxLength(300);
        builder.Property(category => category.ImageContentType).HasMaxLength(100);
        builder.Property(category => category.IsActive).IsRequired();
        builder.HasIndex(category => category.NormalizedName)
            .IsUnique()
            .HasDatabaseName("IX_MedicalDeviceCategories_NormalizedName");
        builder.HasData(MedicalDeviceCategory.CreateDefaultCategories());
    }
}