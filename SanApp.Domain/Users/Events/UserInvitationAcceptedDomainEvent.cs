using SanApp.Domain.Common;

namespace SanApp.Domain.Users.Events;

public sealed record UserInvitationAcceptedDomainEvent(ProgramUserId ProgramUserId, Guid InvitationId) : DomainEvent;
