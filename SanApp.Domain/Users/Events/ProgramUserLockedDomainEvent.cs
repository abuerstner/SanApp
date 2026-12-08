using SanApp.Domain.Common;

namespace SanApp.Domain.Users.Events;

public sealed record ProgramUserLockedDomainEvent(ProgramUserId ProgramUserId) : DomainEvent;
