using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Permissions;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");
        builder.HasKey(permission => permission.Id);
        builder.Property(permission => permission.Id)
            .HasConversion(id => id.Value, value => new PermissionId(value))
            .ValueGeneratedNever();
        builder.Property(permission => permission.Key)
            .HasConversion(key => key.Value, value => PermissionKey.FromStoredValue(value))
            .IsRequired();
        builder.Property(permission => permission.DisplayNameDe).IsRequired();
        builder.Property(permission => permission.DescriptionDe).IsRequired();
        builder.Property(permission => permission.IsActive).IsRequired();
        builder.HasIndex(permission => permission.Key).IsUnique();
    }
}
