using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class MedicalDeviceSettingsConfiguration : IEntityTypeConfiguration<MedicalDeviceSettings>
{
    public void Configure(EntityTypeBuilder<MedicalDeviceSettings> builder)
    {
        builder.ToTable("MedicalDeviceSettings", table =>
        {
            table.HasCheckConstraint("CK_MedicalDeviceSettings_Singleton", "\"Id\" = 1");
            table.HasCheckConstraint("CK_MedicalDeviceSettings_WarningMonths_NonNegative", "\"WarningMonths\" >= 0");
            table.HasCheckConstraint(
                "CK_MedicalDeviceSettings_DefaultInspectionIntervalMonths_Positive",
                "\"DefaultInspectionIntervalMonths\" > 0");
        });
        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.WarningMonths).IsRequired();
        builder.Property(settings => settings.DefaultInspectionIntervalMonths).IsRequired();
        builder.HasData(MedicalDeviceSettings.CreateDefault());
    }
}