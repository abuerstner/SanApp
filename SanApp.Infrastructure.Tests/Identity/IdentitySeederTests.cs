using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Common;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Events;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using SanApp.Infrastructure.Persistence.Repositories;
using Xunit;

namespace SanApp.Infrastructure.Tests.Identity;

public sealed class IdentitySeederTests
{
    [Fact]
    public async Task SeedAsync_is_idempotent_and_requires_bootstrap_password_change()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bootstrap:AdminEmail"] = "admin@example.org",
                ["Bootstrap:AdminPassword"] = "Bootstrap-Password123!"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>(options =>
            {
                options.Password.RequiredLength = 12;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();
        services.AddIdentityConfiguration(configuration);
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        var eventDispatcher = new Mock<IDomainEventDispatcher>();
        eventDispatcher.Setup(dispatcher => dispatcher.DispatchAsync(
                It.IsAny<IEnumerable<IDomainEvent>>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        services.AddScoped(_ => eventDispatcher.Object);
        var administratorRepository = new Mock<IAdministratorInvariantRepository>();
        administratorRepository.Setup(repository => repository.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        services.AddScoped(_ => administratorRepository.Object);
        services.AddScoped<IdentitySeeder>();
        services.AddSingleton<IConfiguration>(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

        var firstSeed = await seeder.SeedAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(firstSeed.IsSuccess);
        var bootstrapUser = await dbContext.Users.SingleAsync(cancellationToken).ConfigureAwait(true);
        Assert.True(bootstrapUser.MustChangeBootstrapPassword);
        var administratorRole = await dbContext.ProgramRoles
            .SingleAsync(role => role.IsSystemProtected, cancellationToken)
            .ConfigureAwait(true);
        Assert.Equal(PermissionCatalog.All.Count, await dbContext.RolePermissionGrants
            .CountAsync(grant => grant.RoleId == administratorRole.Id, cancellationToken)
            .ConfigureAwait(true));
        var administratorPermissions = await dbContext.RolePermissionGrants
            .Where(grant => grant.RoleId == administratorRole.Id)
            .Select(grant => grant.PermissionKey.Value)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(true);
        Assert.Contains(PermissionCatalog.MedicalDevicesView, administratorPermissions);
        Assert.Contains(PermissionCatalog.MedicalDevicesManage, administratorPermissions);
        Assert.Contains(PermissionCatalog.MedicalDevicesInspect, administratorPermissions);
        Assert.Contains(PermissionCatalog.MedicalDevicesConfigure, administratorPermissions);
        Assert.Contains(PermissionCatalog.MedicalDevicesNotifications, administratorPermissions);

        bootstrapUser.MustChangeBootstrapPassword = false;
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        var secondSeed = await seeder.SeedAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(secondSeed.IsSuccess);
        Assert.Equal(1, await dbContext.Users.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await dbContext.ProgramUsers.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await dbContext.ProgramRoles.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(PermissionCatalog.All.Count, await dbContext.Permissions.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await dbContext.ProgramUserRoles.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.False(bootstrapUser.MustChangeBootstrapPassword);
        Assert.True(await scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>()
            .CheckPasswordAsync(bootstrapUser, "Bootstrap-Password123!").ConfigureAwait(true));
    }
}
