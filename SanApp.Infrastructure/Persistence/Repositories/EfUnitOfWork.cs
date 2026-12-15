using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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

        try
        {
            return await ExecuteInTransactionCoreAsync(operation, cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException exception) when (IsSerializationConflict(exception))
        {
            dbContext.ChangeTracker.Clear();
            return ConcurrentChangeConflict();
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException postgresException && IsSerializationConflict(postgresException))
        {
            dbContext.ChangeTracker.Clear();
            return ConcurrentChangeConflict();
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<OperationResult> ExecuteInTransactionCoreAsync(
        Func<CancellationToken, Task<OperationResult>> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);
        var result = await operation(cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            dbContext.ChangeTracker.Clear();
            return result;
        }

        var aggregates = dbContext.ChangeTracker.Entries<AggregateRoot>()
            .Select(entry => entry.Entity)
            .ToArray();
        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToArray();
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (IsMedicalDeviceInventoryNumberConflict(exception))
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            dbContext.ChangeTracker.Clear();
            return OperationResult.Failure(new ResultError(
                "MedicalDevices.InventoryNumberAlreadyExists",
                "Ein Gerät mit dieser Inventarnummer ist bereits vorhanden.",
                ResultErrorType.Conflict));
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        foreach (var aggregate in aggregates)
        {
            aggregate.ClearDomainEvents();
        }

        await eventDispatcher.DispatchAsync(domainEvents, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static bool IsMedicalDeviceInventoryNumberConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_MedicalDevices_NormalizedInventoryNumber"
        };

    private static bool IsSerializationConflict(PostgresException exception) =>
        exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;

    private static OperationResult ConcurrentChangeConflict() => OperationResult.Failure(new ResultError(
        "Common.ConcurrentChange",
        "Die Änderung kollidiert mit einer gleichzeitigen Änderung. Bitte versuchen Sie es erneut.",
        ResultErrorType.Conflict));
}
