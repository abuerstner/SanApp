using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Vehicles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class VehicleSettingsConfiguration : IEntityTypeConfiguration<VehicleSettings>
{
    public void Configure(EntityTypeBuilder<VehicleSettings> builder)
    {
        builder.ToTable("VehicleSettings", table =>
        {
            table.HasCheckConstraint("CK_VehicleSettings_Singleton", "\"Id\" = 1");
            table.HasCheckConstraint("CK_VehicleSettings_WarningMonths_NonNegative", "\"WarningMonths\" >= 0");
        });
        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.WarningMonths).IsRequired();
        builder.HasData(VehicleSettings.CreateDefault());
    }
}