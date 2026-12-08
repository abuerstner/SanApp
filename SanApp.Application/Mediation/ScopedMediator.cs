using System.Runtime.CompilerServices;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Notifications;
using Cortex.Mediator.Queries;
using Cortex.Mediator.Streaming;
using Microsoft.Extensions.DependencyInjection;

namespace SanApp.Application.Mediation;

/// <summary>
/// Runs every top-level command, query, notification and stream in its own DI scope, so that scoped services
/// (notably the DbContext, unit of work and Identity managers) are never shared between concurrent operations of
/// a long-lived scope such as a Blazor circuit. Nested calls made inside an operation reuse that operation's scope.
/// </summary>
public sealed class ScopedMediator(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    OperationScope operationScope) : IMediator
{
    public async Task<TResult> SendCommandAsync<TCommand, TResult>(
        TCommand command,
        CancellationToken cancellationToken = default)
        where TCommand : ICommand<TResult>
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            return await mediator.SendCommandAsync<TCommand, TResult>(command, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    public async Task<TResult> SendCommandAsync<TResult>(
        ICommand<TResult> command,
        CancellationToken cancellationToken = default)
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            return await mediator.SendCommandAsync(command, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendCommandAsync<TCommand>(TCommand command, CancellationToken cancellationToken = default)
        where TCommand : ICommand
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            await mediator.SendCommandAsync(command, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendCommandAsync(ICommand command, CancellationToken cancellationToken = default)
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            await mediator.SendCommandAsync(command, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<TResult> SendQueryAsync<TQuery, TResult>(
        TQuery query,
        CancellationToken cancellationToken = default)
        where TQuery : IQuery<TResult>
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            return await mediator.SendQueryAsync<TQuery, TResult>(query, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<TResult> SendQueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default)
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            return await mediator.SendQueryAsync(query, cancellationToken).ConfigureAwait(false);
        }
    }

    public IAsyncEnumerable<TResult> CreateStream<TQuery, TResult>(
        TQuery query,
        CancellationToken cancellationToken = default)
        where TQuery : IStreamQuery<TResult> =>
        Stream(mediator => mediator.CreateStream<TQuery, TResult>(query, cancellationToken), cancellationToken);

    public IAsyncEnumerable<TResult> CreateStream<TResult>(
        IStreamQuery<TResult> query,
        CancellationToken cancellationToken = default) =>
        Stream(mediator => mediator.CreateStream(query, cancellationToken), cancellationToken);

    public async Task PublishAsync<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            await mediator.PublishAsync(notification, cancellationToken).ConfigureAwait(false);
        }
    }

    private async IAsyncEnumerable<TResult> Stream<TResult>(
        Func<IMediator, IAsyncEnumerable<TResult>> createStream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var scope = Begin(out var mediator);
        await using (scope.ConfigureAwait(false))
        {
            await foreach (var item in createStream(mediator).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                yield return item;
            }
        }
    }

    // Returns the scope to dispose, or a no-op when the call already runs inside an operation scope.
    private IAsyncDisposable Begin(out IMediator mediator)
    {
        if (operationScope.IsActive)
        {
            mediator = new Mediator(services);
            return NoopDisposable.Instance;
        }

        var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<OperationScope>().Begin(services);
        mediator = new Mediator(scope.ServiceProvider);
        return scope;
    }

    private sealed class NoopDisposable : IAsyncDisposable
    {
        public static readonly NoopDisposable Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
