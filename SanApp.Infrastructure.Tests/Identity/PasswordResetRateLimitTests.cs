using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Identity;

public sealed class PasswordResetRateLimitTests
{
    [Fact]
    public async Task Rate_limiter_enforces_account_and_client_sliding_window_limits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = CreateConfiguration();
        var timeProvider = new ManualTimeProvider(DateTimeOffset.Parse("2026-12-07T08:00:00Z"));
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var limiter = new PasswordResetRateLimiter(
            dbContext, configuration, timeProvider, NullLogger<PasswordResetRateLimiter>.Instance);

        for (var index = 0; index < 3; index++)
        {
            var allowed = await limiter.TryAcquireAsync("member@example.org", $"192.0.2.{index + 1}", cancellationToken).ConfigureAwait(true);
            Assert.True(allowed.IsSuccess);
            Assert.True(allowed.Value);
        }

        var accountLimited = await limiter.TryAcquireAsync("member@example.org", "192.0.2.20", cancellationToken).ConfigureAwait(true);
        Assert.True(accountLimited.IsSuccess);
        Assert.False(accountLimited.Value);

        for (var index = 0; index < 10; index++)
        {
            var allowed = await limiter.TryAcquireAsync($"member{index}@example.org", "198.51.100.10", cancellationToken).ConfigureAwait(true);
            Assert.True(allowed.IsSuccess);
            Assert.True(allowed.Value);
        }

        var clientLimited = await limiter.TryAcquireAsync("another@example.org", "198.51.100.10", cancellationToken).ConfigureAwait(true);
        Assert.True(clientLimited.IsSuccess);
        Assert.False(clientLimited.Value);

        timeProvider.Advance(TimeSpan.FromMinutes(60).Add(TimeSpan.FromTicks(1)));
        var afterWindow = await limiter.TryAcquireAsync("member@example.org", "198.51.100.10", cancellationToken).ConfigureAwait(true);
        Assert.True(afterWindow.IsSuccess);
        Assert.True(afterWindow.Value);
        Assert.DoesNotContain("member@example.org", string.Join(" ", dbContext.PasswordResetRateLimitHits.Select(hit => hit.Fingerprint)));
        Assert.DoesNotContain("198.51.100.10", string.Join(" ", dbContext.PasswordResetRateLimitHits.Select(hit => hit.Fingerprint)));
    }

    [Fact]
    public async Task Rate_limiter_fails_closed_when_shared_storage_is_unavailable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"PasswordResetRateLimitHits\"", cancellationToken).ConfigureAwait(true);
        var limiter = new PasswordResetRateLimiter(
            dbContext,
            CreateConfiguration(),
            TimeProvider.System,
            NullLogger<PasswordResetRateLimiter>.Instance);

        var result = await limiter.TryAcquireAsync("member@example.org", "192.0.2.10", cancellationToken).ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Equal("PasswordReset.RateLimitStoreUnavailable", Assert.Single(result.Errors).Code);
    }

    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Identity:PasswordRecovery:RateLimitKey"] = "test-only-hmac-key"
        })
        .Build();

    private sealed class ManualTimeProvider(DateTimeOffset currentTime) : TimeProvider
    {
        private DateTimeOffset _currentTime = currentTime;

        public override DateTimeOffset GetUtcNow() => _currentTime;

        public void Advance(TimeSpan duration) => _currentTime += duration;
    }
}
