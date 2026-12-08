using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SanApp.Application.Common.Email;
using SanApp.Application.Common.Results;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Identity;

public sealed class PasswordResetServiceTests
{
    [Fact]
    public async Task Request_does_not_send_email_when_rate_limit_storage_is_unavailable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = CreateConfiguration();
        var (provider, _, sentMessages) = await CreateProviderAsync(connection, configuration, cancellationToken).ConfigureAwait(true);
        await using var serviceProvider = provider;
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE \"PasswordResetRateLimitHits\"", cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUser = await CreateUserAsync(userManager, cancellationToken).ConfigureAwait(true);
        var resetService = scope.ServiceProvider.GetRequiredService<PasswordResetService>();

        var result = await resetService.RequestAsync(identityUser.Email!, "192.0.2.10", cancellationToken).ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Empty(sentMessages);
    }

    [Fact]
    public async Task Reset_changes_password_once_and_preserves_account_lock()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = CreateConfiguration();
        var (provider, emailSender, sentMessages) = await CreateProviderAsync(connection, configuration, cancellationToken).ConfigureAwait(true);
        await using var serviceProvider = provider;
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUser = await CreateUserAsync(userManager, cancellationToken).ConfigureAwait(true);
        identityUser.LockoutEnabled = true;
        identityUser.LockoutEnd = DateTimeOffset.UtcNow.AddDays(1);
        Assert.True((await userManager.UpdateAsync(identityUser).ConfigureAwait(true)).Succeeded);
        var resetService = scope.ServiceProvider.GetRequiredService<PasswordResetService>();

        var requestResult = await resetService.RequestAsync(identityUser.Email!, "192.0.2.10", cancellationToken).ConfigureAwait(true);

        Assert.True(requestResult.IsSuccess);
        var link = Assert.Single(sentMessages).TextBody.Split('\n')
            .Single(line => line.StartsWith("https://", StringComparison.Ordinal));
        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        var token = query["token"].ToString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        var resetResult = await resetService.CompleteAsync(
            identityUser.Id, token, "NewPassword123!", cancellationToken).ConfigureAwait(true);

        Assert.True(resetResult.IsSuccess);
        Assert.True(await userManager.CheckPasswordAsync(identityUser, "NewPassword123!").ConfigureAwait(true));
        Assert.True(await userManager.GetLockoutEndDateAsync(identityUser).ConfigureAwait(true) > DateTimeOffset.UtcNow);
        var reuseResult = await resetService.CompleteAsync(
            identityUser.Id, token, "AnotherPassword123!", cancellationToken).ConfigureAwait(true);
        Assert.False(reuseResult.IsSuccess);
    }

    [Fact]
    public async Task Expired_reset_token_does_not_change_password()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = CreateConfiguration("-00:00:01");
        var (provider, _, sentMessages) = await CreateProviderAsync(connection, configuration, cancellationToken).ConfigureAwait(true);
        await using var serviceProvider = provider;
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUser = await CreateUserAsync(userManager, cancellationToken).ConfigureAwait(true);
        var resetService = scope.ServiceProvider.GetRequiredService<PasswordResetService>();

        var requestResult = await resetService.RequestAsync(identityUser.Email!, "192.0.2.10", cancellationToken).ConfigureAwait(true);
        Assert.True(requestResult.IsSuccess);
        var link = Assert.Single(sentMessages).TextBody.Split('\n')
            .Single(line => line.StartsWith("https://", StringComparison.Ordinal));
        var token = QueryHelpers.ParseQuery(new Uri(link).Query)["token"].ToString();

        var resetResult = await resetService.CompleteAsync(
            identityUser.Id, token, "NewPassword123!", cancellationToken).ConfigureAwait(true);

        Assert.False(resetResult.IsSuccess);
        Assert.True(await userManager.CheckPasswordAsync(identityUser, "CurrentPassword123!").ConfigureAwait(true));
        Assert.False(await userManager.CheckPasswordAsync(identityUser, "NewPassword123!").ConfigureAwait(true));
    }

    private static IConfiguration CreateConfiguration(string lifetime = "01:00:00") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Identity:PublicBaseUrl"] = "https://sanapp.example.org/",
            ["Identity:PasswordRecovery:RateLimitKey"] = "test-only-hmac-key",
            ["Identity:PasswordRecovery:Lifetime"] = lifetime
        })
        .Build();

    private static async Task<(ServiceProvider Provider, Mock<IEmailSender> EmailSender, List<EmailMessage> SentMessages)>
        CreateProviderAsync(SqliteConnection connection, IConfiguration configuration, CancellationToken cancellationToken)
    {
        var sentMessages = new List<EmailMessage>();
        var emailSender = new Mock<IEmailSender>();
        emailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((message, _) => sentMessages.Add(message))
            .ReturnsAsync(OperationResult.Success());
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();
        services.AddIdentityConfiguration(configuration);
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddScoped(_ => emailSender.Object);
        services.AddScoped<PasswordResetRateLimiter>();
        services.AddScoped<PasswordResetService>();
        var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        return (provider, emailSender, sentMessages);
    }

    private static async Task<SanAppIdentityUser> CreateUserAsync(
        UserManager<SanAppIdentityUser> userManager,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = new SanAppIdentityUser
        {
            Id = Guid.NewGuid(),
            ProgramUserId = Guid.NewGuid(),
            UserName = "member@example.org",
            Email = "member@example.org",
            EmailConfirmed = true
        };
        Assert.True((await userManager.CreateAsync(user, "CurrentPassword123!").ConfigureAwait(true)).Succeeded);
        return user;
    }
}
