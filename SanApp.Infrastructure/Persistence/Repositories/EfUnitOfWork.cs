using System.Data;
using Microsoft.EntityFrameworkCore;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Domain.Common;
using SanApp.Infrastructure.Events;

namespace SanApp.Infrastructure.Persistence.Repositories;

public sealed class EfUnitOfWork(AppDbContext dbContext, IDomainEventDispatcher eventDispatcher) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var aggregates = dbContext.ChangeTracker.Entries<AggregateRoot>()
            .Select(entry => entry.Entity)
            .ToArray();
        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToArray();

        var affectedEntries = await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var aggregate in aggregates)
        {
            aggregate.ClearDomainEvents();
        }

        await eventDispatcher.DispatchAsync(domainEvents, cancellationToken).ConfigureAwait(false);
        return affectedEntries;
    }

    public async Task<OperationResult> ExecuteInTransactionAsync(
        Func<CancellationToken, Task<OperationResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);
        var result = await operation(cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }

        var aggregates = dbContext.ChangeTracker.Entries<AggregateRoot>()
            .Select(entry => entry.Entity)
            .ToArray();
        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToArray();
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        foreach (var aggregate in aggregates)
        {
            aggregate.ClearDomainEvents();
        }

        await eventDispatcher.DispatchAsync(domainEvents, cancellationToken).ConfigureAwait(false);
        return result;
    }
}
