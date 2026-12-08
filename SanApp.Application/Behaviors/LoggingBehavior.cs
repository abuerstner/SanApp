using System.Diagnostics;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Notifications;
using Cortex.Mediator.Queries;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Behaviors;

public sealed class CommandLoggingBehavior<TCommand, TResult>(ILogger<CommandLoggingBehavior<TCommand, TResult>> logger)
    : ICommandPipelineBehavior<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : IOperationResult
{
    private static readonly ActivitySource ActivitySource = new("SanApp.Application");

    public async Task<TResult> Handle(
        TCommand command,
        CommandHandlerDelegate<TResult> next,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity($"command {typeof(TCommand).Name}", ActivityKind.Internal);
        activity?.SetTag("operation.kind", "command");
        activity?.SetTag("operation.type", typeof(TCommand).Name);
        var stopwatch = Stopwatch.StartNew();
        logger.LogInformation("Handling command {CommandType}", typeof(TCommand).Name);
        var result = await next().ConfigureAwait(false);
        logger.LogInformation(
            "Handled command {CommandType} in {ElapsedMilliseconds} ms with success {IsSuccess}",
            typeof(TCommand).Name,
            stopwatch.ElapsedMilliseconds,
            result.IsSuccess);
        return result;
    }
}

public sealed class QueryLoggingBehavior<TQuery, TResult>(ILogger<QueryLoggingBehavior<TQuery, TResult>> logger)
    : IQueryPipelineBehavior<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : IOperationResult
{
    private static readonly ActivitySource ActivitySource = new("SanApp.Application");

    public async Task<TResult> Handle(
        TQuery query,
        QueryHandlerDelegate<TResult> next,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity($"query {typeof(TQuery).Name}", ActivityKind.Internal);
        activity?.SetTag("operation.kind", "query");
        activity?.SetTag("operation.type", typeof(TQuery).Name);
        var stopwatch = Stopwatch.StartNew();
        logger.LogInformation("Handling query {QueryType}", typeof(TQuery).Name);
        var result = await next().ConfigureAwait(false);
        logger.LogInformation(
            "Handled query {QueryType} in {ElapsedMilliseconds} ms with success {IsSuccess}",
            typeof(TQuery).Name,
            stopwatch.ElapsedMilliseconds,
            result.IsSuccess);
        return result;
    }
}

public sealed class NotificationLoggingBehavior<TNotification>(
    ILogger<NotificationLoggingBehavior<TNotification>> logger)
    : INotificationPipelineBehavior<TNotification>
    where TNotification : INotification
{
    public async Task Handle(
        TNotification notification,
        NotificationHandlerDelegate next,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        logger.LogInformation("Publishing notification {NotificationType}", typeof(TNotification).Name);
        await next().ConfigureAwait(false);
        logger.LogInformation(
            "Published notification {NotificationType} in {ElapsedMilliseconds} ms",
            typeof(TNotification).Name,
            stopwatch.ElapsedMilliseconds);
    }
}
