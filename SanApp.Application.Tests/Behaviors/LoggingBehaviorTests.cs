using Cortex.Mediator.Commands;
using Microsoft.Extensions.Logging;
using SanApp.Application.Behaviors;
using SanApp.Application.Common.Results;
using Xunit;

namespace SanApp.Application.Tests.Behaviors;

public sealed class LoggingBehaviorTests
{
    [Fact]
    public async Task Command_logging_records_start_completion_and_result_without_request_values()
    {
        var logger = new RecordingLogger<CommandLoggingBehavior<TestCommand, OperationResult>>();
        var behavior = new CommandLoggingBehavior<TestCommand, OperationResult>(logger);

        var result = await behavior.Handle(
            new TestCommand("private-value"),
            () => Task.FromResult(OperationResult.Success()),
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Contains(logger.Messages, message => message.Contains("Handling command TestCommand", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("Handled command TestCommand", StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, message => message.Contains("private-value", StringComparison.Ordinal));
    }

    private sealed record TestCommand(string Value) : ICommand<OperationResult>;

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
