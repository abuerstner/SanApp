using SanApp.Domain.Common;

namespace SanApp.Domain.Users.Events;

public sealed record UserInvitationCreatedDomainEvent(
    ProgramUserId ProgramUserId,
    Guid InvitationId,
    int Generation) : DomainEvent;
