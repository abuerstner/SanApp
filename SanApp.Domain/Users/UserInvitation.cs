namespace SanApp.Domain.Users;

public sealed class UserInvitation
{
    private UserInvitation()
    {
    }

    internal UserInvitation(ProgramUserId programUserId, int generation, DateTimeOffset createdAtUtc, TimeSpan lifetime)
    {
        Id = Guid.NewGuid();
        ProgramUserId = programUserId;
        Generation = generation;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = createdAtUtc.Add(lifetime);
        Status = UserInvitationStatus.Pending;
    }

    public Guid Id { get; private set; }

    public ProgramUserId ProgramUserId { get; private set; }

    public int Generation { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public UserInvitationStatus Status { get; private set; }

    public DateTimeOffset? LastSentAtUtc { get; private set; }

    internal bool MarkSent(DateTimeOffset now)
    {
        if (Status is not (UserInvitationStatus.Pending or UserInvitationStatus.DeliveryFailed)
            || now >= ExpiresAtUtc)
        {
            return false;
        }

        Status = UserInvitationStatus.Sent;
        LastSentAtUtc = now;
        return true;
    }

    internal bool MarkDeliveryFailed()
    {
        if (Status is not (UserInvitationStatus.Pending or UserInvitationStatus.Sent))
        {
            return false;
        }

        Status = UserInvitationStatus.DeliveryFailed;
        return true;
    }

    internal bool TryAccept(DateTimeOffset now)
    {
        if (Status != UserInvitationStatus.Sent || now >= ExpiresAtUtc)
        {
            if (now >= ExpiresAtUtc && Status == UserInvitationStatus.Sent)
            {
                Status = UserInvitationStatus.Expired;
            }

            return false;
        }

        Status = UserInvitationStatus.Accepted;
        return true;
    }

    internal void Supersede()
    {
        if (Status is UserInvitationStatus.Pending or UserInvitationStatus.Sent or UserInvitationStatus.DeliveryFailed)
        {
            Status = UserInvitationStatus.Superseded;
        }
    }
}
