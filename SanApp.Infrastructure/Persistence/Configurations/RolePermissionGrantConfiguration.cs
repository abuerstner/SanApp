using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class RolePermissionGrantConfiguration : IEntityTypeConfiguration<RolePermissionGrant>
{
    public void Configure(EntityTypeBuilder<RolePermissionGrant> builder)
    {
        builder.ToTable("RolePermissionGrants");
        builder.HasKey(grant => new { grant.RoleId, grant.PermissionKey });
        builder.Property(grant => grant.RoleId)
            .HasConversion(id => id.Value, value => new RoleId(value));
        builder.Property(grant => grant.PermissionKey)
            .HasConversion(key => key.Value, value => PermissionKey.FromStoredValue(value));
    }
}
