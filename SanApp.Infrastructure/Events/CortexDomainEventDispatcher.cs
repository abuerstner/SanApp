using Cortex.Mediator;
using SanApp.Domain.Common;

namespace SanApp.Infrastructure.Events;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}

public sealed class CortexDomainEventDispatcher(IMediator mediator) : IDomainEventDispatcher
{
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
        {
            await mediator.PublishAsync(new DomainEventNotification(domainEvent), cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
