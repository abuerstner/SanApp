using SanApp.Domain.Common;

namespace SanApp.Domain.Users.Events;

public sealed record ProgramUserUnlockedDomainEvent(ProgramUserId ProgramUserId) : DomainEvent;
