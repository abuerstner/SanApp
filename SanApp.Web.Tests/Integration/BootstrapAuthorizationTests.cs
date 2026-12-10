using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using SanApp.Application;
using SanApp.Application.Identity;
using SanApp.Application.Permissions;
using SanApp.Domain.Users;
using SanApp.Infrastructure;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using SanApp.Web.Authorization;
using Xunit;

namespace SanApp.Web.Tests.Integration;

public sealed class BootstrapAuthorizationTests
{
    [Fact]
    public async Task PostgreSql_bootstrap_seeds_active_administrator_and_denies_protected_policy_until_password_change()
    {
        var baseConnectionString = Environment.GetEnvironmentVariable("SANAPP_TEST_POSTGRES_CONNECTION");
        if (string.IsNullOrWhiteSpace(baseConnectionString))
        {
            Assert.Skip("Set SANAPP_TEST_POSTGRES_CONNECTION to a disposable PostgreSQL server to run this integration test.");
        }

        var cancellationToken = TestContext.Current.CancellationToken;
        var adminConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString)
        {
            Database = "postgres"
        };
        var databaseName = $"sanapp_it_{Guid.NewGuid():N}";
        await using var adminConnection = new NpgsqlConnection(adminConnectionString.ConnectionString);
        await adminConnection.OpenAsync(cancellationToken).ConfigureAwait(true);
        await using (var createDatabase = adminConnection.CreateCommand())
        {
            createDatabase.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await createDatabase.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(true);
        }

        try
        {
            var testConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString.ConnectionString)
            {
                Database = databaseName
            };
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:sanapp"] = testConnectionString.ConnectionString,
                    ["Bootstrap:AdminEmail"] = "bootstrap-admin@example.test",
                    ["Bootstrap:AdminPassword"] = "TemporaryAdmin123!",
                    ["Identity:PasswordRecovery:RateLimitKey"] = "integration-only-test-key",
                    ["Identity:PublicBaseUrl"] = "https://localhost/"
                })
                .Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddDataProtection();
            services.AddApplication();
            services.AddInfrastructure(configuration);

            await using var serviceProvider = services.BuildServiceProvider();
            await using var scope = serviceProvider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
            Assert.True((await seeder.SeedAsync(cancellationToken).ConfigureAwait(true)).IsSuccess);
            Assert.True((await seeder.SeedAsync(cancellationToken).ConfigureAwait(true)).IsSuccess);

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
            var administrator = await userManager.FindByEmailAsync("bootstrap-admin@example.test").ConfigureAwait(true);
            Assert.NotNull(administrator);
            Assert.True(administrator.MustChangeBootstrapPassword);
            Assert.True(await userManager.CheckPasswordAsync(administrator, "TemporaryAdmin123!").ConfigureAwait(true));
            Assert.True(await dbContext.ProgramUsers.AnyAsync(
                user => user.IdentityUserId == administrator.Id && user.Status == ProgramUserStatus.Active,
                cancellationToken).ConfigureAwait(true));

            var claimsFactory = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<SanAppIdentityUser>>();
            var principal = await claimsFactory.CreateAsync(administrator).ConfigureAwait(true);
            Assert.Contains(principal.Claims, claim =>
                claim.Type == IdentityClaimTypes.BootstrapPasswordChangeRequired && claim.Value == "true");

            var policyProvider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));
            var policy = await policyProvider.GetPolicyAsync(PermissionCatalog.UsersView).ConfigureAwait(true);
            Assert.NotNull(policy);
            Assert.Contains(policy.Requirements, requirement => requirement is ActiveProgramUserRequirement);
            Assert.Contains(policy.Requirements, requirement => requirement is PermissionRequirement);
            var bootstrapRequirement = Assert.Single(policy.Requirements.OfType<BootstrapPasswordChangeRequirement>());
            var authorizationContext = new AuthorizationHandlerContext([bootstrapRequirement], principal, null);
            await new BootstrapPasswordChangeHandler().HandleAsync(authorizationContext).ConfigureAwait(true);
            Assert.False(authorizationContext.HasSucceeded);
        }
        finally
        {
            await using var terminateConnections = adminConnection.CreateCommand();
            terminateConnections.CommandText = "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @databaseName";
            terminateConnections.Parameters.AddWithValue("databaseName", databaseName);
            await terminateConnections.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(true);
            await using var dropDatabase = adminConnection.CreateCommand();
            dropDatabase.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\"";
            await dropDatabase.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(true);
        }
    }
}
