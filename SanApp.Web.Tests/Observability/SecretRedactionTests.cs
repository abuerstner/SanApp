using System.Collections.Concurrent;
using System.Diagnostics;
using Cortex.Mediator.Commands;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SanApp.Application.Behaviors;
using SanApp.Application.Common.Results;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Web.Tests.Observability;

public sealed class SecretRedactionTests
{
    [Fact]
    public async Task Aspire_layer_activities_correlate_without_recording_reset_secrets()
    {
        const string email = "private-member@example.test";
        const string password = "PrivatePassword123!";
        const string resetToken = "private-reset-token-value";
        var recordedActivities = new ConcurrentBag<RecordedActivity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "SanApp.Web" or "SanApp.Application" or "SanApp.Infrastructure",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => recordedActivities.Add(new RecordedActivity(
                activity.Source.Name,
                activity.TraceId.ToString(),
                string.Join(" ", activity.Tags.Select(tag => $"{tag.Key}={tag.Value}"))))
        };
        ActivitySource.AddActivityListener(listener);
        var logProvider = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logProvider));
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:PasswordRecovery:RateLimitKey"] = "test-only-key"
            })
            .Build();
        var rateLimiter = new PasswordResetRateLimiter(
            dbContext, configuration, TimeProvider.System, NullLogger<PasswordResetRateLimiter>.Instance);
        var behavior = new CommandLoggingBehavior<SecretResetCommand, OperationResult>(
            loggerFactory.CreateLogger<CommandLoggingBehavior<SecretResetCommand, OperationResult>>());

        using var webActivitySource = new ActivitySource("SanApp.Web");
        using var requestActivity = webActivitySource.StartActivity("http.request", ActivityKind.Server);
        Assert.NotNull(requestActivity);
        var traceId = requestActivity.TraceId.ToString();

        var result = await behavior.Handle(
            new SecretResetCommand(email, password, resetToken),
            async () =>
            {
                var rateLimitResult = await rateLimiter.TryAcquireAsync(
                    email, "192.0.2.10", TestContext.Current.CancellationToken).ConfigureAwait(true);
                return rateLimitResult.IsSuccess
                    ? OperationResult.Success()
                    : OperationResult.Failure(rateLimitResult.Errors.ToArray());
            },
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Contains(recordedActivities, activity => activity.SourceName == "SanApp.Application");
        Assert.Contains(recordedActivities, activity => activity.SourceName == "SanApp.Infrastructure");
        Assert.All(recordedActivities, activity => Assert.Equal(traceId, activity.TraceId));
        Assert.All(logProvider.Messages, message => Assert.Equal(traceId, message.TraceId));
        var capturedTelemetry = string.Join(" ", recordedActivities.Select(activity => activity.Tags)
            .Concat(logProvider.Messages.Select(message => message.Message)));
        Assert.DoesNotContain(email, capturedTelemetry, StringComparison.Ordinal);
        Assert.DoesNotContain(password, capturedTelemetry, StringComparison.Ordinal);
        Assert.DoesNotContain(resetToken, capturedTelemetry, StringComparison.Ordinal);
    }

    private sealed record SecretResetCommand(string Email, string Password, string Token) : ICommand<OperationResult>;

    private sealed record RecordedActivity(string SourceName, string TraceId, string Tags);

    private sealed record RecordedMessage(string TraceId, string Message);

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentBag<RecordedMessage> _messages = [];

        public IReadOnlyCollection<RecordedMessage> Messages => _messages;

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(this);

        public void Dispose()
        {
        }

        private sealed class RecordingLogger(RecordingLoggerProvider provider) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                provider._messages.Add(new RecordedMessage(
                    Activity.Current?.TraceId.ToString() ?? string.Empty,
                    formatter(state, exception)));
            }
        }
    }
}
