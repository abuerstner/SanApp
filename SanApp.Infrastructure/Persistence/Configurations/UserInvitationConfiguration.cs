using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class UserInvitationConfiguration : IEntityTypeConfiguration<UserInvitation>
{
    public void Configure(EntityTypeBuilder<UserInvitation> builder)
    {
        builder.ToTable("UserInvitations", table => table.HasCheckConstraint(
            "CK_UserInvitations_Generation_Positive",
            "\"Generation\" > 0"));
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Status).HasConversion<string>().IsRequired();
        builder.Property(invitation => invitation.ProgramUserId)
            .HasConversion(id => id.Value, value => new ProgramUserId(value));
        builder.Property(invitation => invitation.Generation).IsRequired();
        builder.HasIndex(invitation => new { invitation.ProgramUserId, invitation.Generation }).IsUnique();
        builder.HasIndex(invitation => invitation.ProgramUserId)
            .IsUnique()
            .HasFilter("\"Status\" IN ('Pending', 'Sent', 'DeliveryFailed')");
    }
}
