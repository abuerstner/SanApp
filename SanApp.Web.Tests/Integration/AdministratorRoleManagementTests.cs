using System.Security.Claims;
using Cortex.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SanApp.Application;
using SanApp.Application.Authorization;
using SanApp.Application.Permissions;
using SanApp.Application.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using SanApp.Web.Authorization;
using Xunit;

namespace SanApp.Web.Tests.Integration;

public sealed class AdministratorRoleManagementTests
{
    [Fact]
    public async Task PostgreSql_administrator_holds_every_permission_and_can_create_roles_and_grant_permissions()
    {
        var baseConnectionString = Environment.GetEnvironmentVariable("SANAPP_TEST_POSTGRES_CONNECTION");
        if (string.IsNullOrWhiteSpace(baseConnectionString))
        {
            Assert.Skip("Set SANAPP_TEST_POSTGRES_CONNECTION to a disposable PostgreSQL server to run this integration test.");
        }

        var cancellationToken = TestContext.Current.CancellationToken;
        var adminConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString) { Database = "postgres" };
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
            services.AddHttpContextAccessor();
            services.AddApplication();
            services.AddInfrastructure(configuration);
            services.AddAuthorization();
            services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
            services.AddScoped<IAuthorizationHandler, BootstrapPasswordChangeHandler>();
            services.AddScoped<IAuthorizationHandler, ActiveProgramUserHandler>();
            services.AddScoped<ICurrentUserContext, FixedCurrentUserContext>();
            services.AddSingleton<FixedCurrentUserContext.Holder>();

            await using var provider = services.BuildServiceProvider(validateScopes: true);
            await using (var setupScope = provider.CreateAsyncScope())
            {
                await setupScope.ServiceProvider.GetRequiredService<AppDbContext>().Database
                    .MigrateAsync(cancellationToken).ConfigureAwait(true);
                var seedResult = await setupScope.ServiceProvider.GetRequiredService<IdentitySeeder>()
                    .SeedAsync(cancellationToken).ConfigureAwait(true);
                Assert.True(seedResult.IsSuccess, string.Join(", ", seedResult.Errors.Select(error => error.Code)));
            }

            Guid administratorId;
            await using (var lookupScope = provider.CreateAsyncScope())
            {
                var administratorEmail = EmailAddress.FromStoredValue("bootstrap-admin@example.test");
                administratorId = await lookupScope.ServiceProvider.GetRequiredService<AppDbContext>().ProgramUsers
                    .Where(user => user.Email == administratorEmail)
                    .Select(user => user.IdentityUserId)
                    .SingleAsync(cancellationToken).ConfigureAwait(true);
            }

            provider.GetRequiredService<FixedCurrentUserContext.Holder>().IdentityUserId = administratorId;
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, administratorId.ToString())],
                "Test"));

            await using var circuit = provider.CreateAsyncScope();
            var authorization = circuit.ServiceProvider.GetRequiredService<IAuthorizationService>();
            foreach (var definition in PermissionCatalog.All)
            {
                var authorizationResult = await authorization.AuthorizeAsync(principal, definition.Key)
                    .ConfigureAwait(true);
                Assert.True(authorizationResult.Succeeded, $"Administrator is denied {definition.Key}");
            }

            var mediator = circuit.ServiceProvider.GetRequiredService<IMediator>();
            var created = await mediator.SendAsync(new CreateRoleCommand("Dienstleitung"), cancellationToken)
                .ConfigureAwait(true);
            Assert.True(created.IsSuccess, string.Join(", ", created.Errors.Select(error => error.Code)));
            var roleId = created.Value!.Id;

            foreach (var key in new[] { PermissionCatalog.UsersView, PermissionCatalog.RolesView })
            {
                var grant = await mediator.SendAsync(new GrantPermissionToRoleCommand(roleId, key), cancellationToken)
                    .ConfigureAwait(true);
                Assert.True(grant.IsSuccess, string.Join(", ", grant.Errors.Select(error => error.Code)));
            }

            var roles = await mediator.QueryAsync(new GetRolesQuery(), cancellationToken).ConfigureAwait(true);
            Assert.True(roles.IsSuccess, string.Join(", ", roles.Errors.Select(error => error.Code)));
            var role = Assert.Single(roles.Value!.Roles, item => item.Id == roleId);
            Assert.Equal([PermissionCatalog.RolesView, PermissionCatalog.UsersView], role.PermissionKeys);

            var forPermissions = await mediator.QueryAsync(new GetRolesForPermissionManagementQuery(), cancellationToken)
                .ConfigureAwait(true);
            Assert.True(forPermissions.IsSuccess);
            var options = await mediator.QueryAsync(new GetRoleManagementOptionsQuery(), cancellationToken)
                .ConfigureAwait(true);
            Assert.True(options.IsSuccess, string.Join(", ", options.Errors.Select(error => error.Code)));

            var deleted = await mediator.SendAsync(new DeleteRoleCommand(roleId), cancellationToken)
                .ConfigureAwait(true);
            Assert.True(deleted.IsSuccess, string.Join(", ", deleted.Errors.Select(error => error.Code + ":" + error.Message)));
            var rolesAfterDelete = await mediator.QueryAsync(new GetRolesQuery(), cancellationToken).ConfigureAwait(true);
            Assert.DoesNotContain(rolesAfterDelete.Value!.Roles, item => item.Id == roleId);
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

    private sealed class FixedCurrentUserContext(FixedCurrentUserContext.Holder holder) : ICurrentUserContext
    {
        public Task<Guid?> GetIdentityUserIdAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(holder.IdentityUserId);

        public sealed class Holder
        {
            public Guid IdentityUserId { get; set; }
        }
    }
}
