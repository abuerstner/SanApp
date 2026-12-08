using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SanApp.Infrastructure.Identity;

namespace SanApp.Infrastructure.Persistence.Configurations;

public sealed class PasswordResetRateLimitHitConfiguration : IEntityTypeConfiguration<PasswordResetRateLimitHit>
{
    public void Configure(EntityTypeBuilder<PasswordResetRateLimitHit> builder)
    {
        builder.ToTable("PasswordResetRateLimitHits");
        builder.HasKey(hit => hit.Id);
        builder.Property(hit => hit.Fingerprint).HasMaxLength(64).IsRequired();
        builder.Property(hit => hit.OccurredAtUtc).IsRequired();
        builder.HasIndex(hit => new { hit.Fingerprint, hit.OccurredAtUtc });
    }
}
