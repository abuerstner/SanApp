namespace SanApp.Domain.Users;

public enum UserInvitationStatus
{
    Pending,
    Sent,
    DeliveryFailed,
    Accepted,
    Superseded,
    Expired
}
