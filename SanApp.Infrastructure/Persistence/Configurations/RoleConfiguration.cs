using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Roles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Id)
            .HasConversion(id => id.Value, value => new RoleId(value))
            .ValueGeneratedNever();
        builder.Property(role => role.Name).IsRequired();
        builder.Property(role => role.NormalizedName).IsRequired();
        builder.Property(role => role.IsSystemProtected).IsRequired();
        builder.HasIndex(role => role.NormalizedName).IsUnique();
        builder.HasMany(role => role.PermissionGrants)
            .WithOne()
            .HasForeignKey(grant => grant.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(role => role.PermissionGrants).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
