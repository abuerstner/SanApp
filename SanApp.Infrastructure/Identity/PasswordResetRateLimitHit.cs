namespace SanApp.Infrastructure.Identity;

public sealed class PasswordResetRateLimitHit
{
    private PasswordResetRateLimitHit()
    {
    }

    public PasswordResetRateLimitHit(string fingerprint, DateTimeOffset occurredAtUtc)
    {
        Id = Guid.NewGuid();
        Fingerprint = fingerprint;
        OccurredAtUtc = occurredAtUtc.UtcDateTime;
    }

    public Guid Id { get; private set; }

    public string Fingerprint { get; private set; } = string.Empty;

    public DateTime OccurredAtUtc { get; private set; }
}
