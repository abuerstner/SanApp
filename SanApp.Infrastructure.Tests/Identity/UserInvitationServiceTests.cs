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

public sealed class UserInvitationServiceTests
{
    [Fact]
    public async Task Invitation_token_activates_user_once_and_sets_password()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:PublicBaseUrl"] = "https://sanapp.example.org/",
                ["Identity:Invitation:Lifetime"] = "72:00:00"
            })
            .Build();
        var emailSender = new Mock<IEmailSender>();
        EmailMessage? sentMessage = null;
        emailSender.Setup(sender => sender.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((message, _) => sentMessage = message)
            .ReturnsAsync(OperationResult.Success());
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<InvitationTokenProvider>(InvitationTokenProvider.ProviderName);
        services.AddIdentityConfiguration(configuration);
        services.AddScoped(_ => emailSender.Object);
        services.AddScoped<UserInvitationService>();
        services.AddSingleton<IConfiguration>(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUser = new SanAppIdentityUser
        {
            Id = Guid.NewGuid(),
            ProgramUserId = Guid.NewGuid(),
            UserName = "invited@example.org",
            Email = "invited@example.org",
            EmailConfirmed = false
        };
        var createResult = await userManager.CreateAsync(identityUser).ConfigureAwait(true);
        Assert.True(createResult.Succeeded);
        var invitationService = scope.ServiceProvider.GetRequiredService<UserInvitationService>();

        var sendResult = await invitationService.SendInvitationAsync(
            identityUser.Id,
            identityUser.Email,
            "Eingeladene Person",
            1,
            DateTimeOffset.UtcNow.AddHours(72),
            cancellationToken).ConfigureAwait(true);

        Assert.True(sendResult.IsSuccess);
        Assert.NotNull(sentMessage);
        var link = sentMessage.TextBody.Split('\n').Single(line => line.StartsWith("https://", StringComparison.Ordinal));
        var token = QueryHelpers.ParseQuery(new Uri(link).Query)["token"].ToString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        var invalidPasswordResult = await invitationService.AcceptInvitationAsync(
            identityUser.Id,
            1,
            token,
            "lowercasepassword123!",
            cancellationToken).ConfigureAwait(true);
        Assert.False(invalidPasswordResult.IsSuccess);
        Assert.False(identityUser.EmailConfirmed);
        Assert.Null(identityUser.PasswordHash);

        var acceptResult = await invitationService.AcceptInvitationAsync(
            identityUser.Id,
            1,
            token,
            "Secure-Password123!",
            cancellationToken).ConfigureAwait(true);

        Assert.True(acceptResult.IsSuccess);
        Assert.True(identityUser.EmailConfirmed);
        Assert.True(await userManager.CheckPasswordAsync(identityUser, "Secure-Password123!").ConfigureAwait(true));
        var reuseResult = await invitationService.AcceptInvitationAsync(
            identityUser.Id,
            1,
            token,
            "Secure-Password123!",
            cancellationToken).ConfigureAwait(true);
        Assert.False(reuseResult.IsSuccess);
    }
}
