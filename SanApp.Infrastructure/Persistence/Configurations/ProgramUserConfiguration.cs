using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Identity;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class ProgramUserConfiguration : IEntityTypeConfiguration<ProgramUser>
{
    public void Configure(EntityTypeBuilder<ProgramUser> builder)
    {
        builder.ToTable("ProgramUsers");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id)
            .HasConversion(id => id.Value, value => new ProgramUserId(value))
            .ValueGeneratedNever();
        builder.Property(user => user.Email)
            .HasConversion(email => email.Value, value => EmailAddress.FromStoredValue(value))
            .IsRequired();
        builder.Property(user => user.FirstName).IsRequired();
        builder.Property(user => user.LastName).IsRequired();
        builder.Property(user => user.Status).HasConversion<string>().IsRequired();
        builder.Property(user => user.IdentityUserId).IsRequired();
        builder.HasIndex(user => user.Email).IsUnique();
        builder.HasIndex(user => user.IdentityUserId).IsUnique();
        builder.HasOne<SanAppIdentityUser>()
            .WithOne()
            .HasForeignKey<ProgramUser>(user => user.IdentityUserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(user => user.Invitations)
            .WithOne()
            .HasForeignKey(invitation => invitation.ProgramUserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(user => user.Invitations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
