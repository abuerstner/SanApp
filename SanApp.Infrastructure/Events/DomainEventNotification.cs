using Cortex.Mediator.Notifications;
using SanApp.Domain.Common;

namespace SanApp.Infrastructure.Events;

public sealed record DomainEventNotification(IDomainEvent DomainEvent) : INotification;
