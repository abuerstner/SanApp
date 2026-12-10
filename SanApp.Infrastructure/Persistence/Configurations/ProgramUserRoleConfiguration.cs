using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class ProgramUserRoleConfiguration : IEntityTypeConfiguration<ProgramUserRole>
{
    public void Configure(EntityTypeBuilder<ProgramUserRole> builder)
    {
        builder.ToTable("ProgramUserRoles");
        builder.HasKey(userRole => new { userRole.ProgramUserId, userRole.RoleId });
        builder.Property(userRole => userRole.ProgramUserId)
            .HasConversion(id => id.Value, value => new ProgramUserId(value));
        builder.Property(userRole => userRole.RoleId)
            .HasConversion(id => id.Value, value => new RoleId(value));
        builder.Property(userRole => userRole.AssignedByUserId)
            .HasConversion(id => id.HasValue ? id.Value.Value : (Guid?)null,
                value => value.HasValue ? new ProgramUserId(value.Value) : null);
        builder.HasOne<ProgramUser>()
            .WithMany()
            .HasForeignKey(userRole => userRole.ProgramUserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(userRole => userRole.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ProgramUser>()
            .WithMany()
            .HasForeignKey(userRole => userRole.AssignedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
