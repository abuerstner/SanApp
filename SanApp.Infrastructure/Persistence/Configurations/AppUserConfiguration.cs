using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Infrastructure.Identity;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<SanAppIdentityUser>
{
    public void Configure(EntityTypeBuilder<SanAppIdentityUser> builder)
    {
        builder.ToTable("AspNetUsers");
        builder.Property(user => user.ProgramUserId).IsRequired();
        builder.Property(user => user.MustChangeBootstrapPassword).IsRequired();
        builder.HasIndex(user => user.ProgramUserId).IsUnique();
        builder.HasIndex(user => user.NormalizedEmail).IsUnique();
    }
}
