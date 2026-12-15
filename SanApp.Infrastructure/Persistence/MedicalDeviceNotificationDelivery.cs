using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Persistence;

public sealed class MedicalDeviceNotificationDelivery
{
    private MedicalDeviceNotificationDelivery()
    {
    }

    public MedicalDeviceNotificationDelivery(
        Guid id,
        Guid transitionId,
        ProgramUserId programUserId,
        DateTimeOffset nextAttemptAtUtc)
    {
        Id = id;
        TransitionId = transitionId;
        ProgramUserId = programUserId;
        NextAttemptAtUtc = nextAttemptAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid TransitionId { get; private set; }

    public ProgramUserId ProgramUserId { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public DateTimeOffset? LeaseExpiresAtUtc { get; private set; }

    public Guid? ClaimId { get; private set; }

    public DateTimeOffset? SentAtUtc { get; private set; }

    public DateTimeOffset? DiscardedAtUtc { get; private set; }

    public string? LastError { get; private set; }
}