using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application.Identity;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Identity;

public sealed class UserAccessInvalidationTests
{
    [Fact]
    public async Task Administrative_lock_changes_security_stamp_and_rejects_existing_session()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddIdentityConfiguration(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUser = new SanAppIdentityUser
        {
            Id = Guid.NewGuid(),
            ProgramUserId = ProgramUserId.New().Value,
            UserName = "active-admin@example.org",
            Email = "active-admin@example.org",
            EmailConfirmed = true,
            LockoutEnabled = true
        };
        Assert.True((await userManager.CreateAsync(identityUser).ConfigureAwait(true)).Succeeded);
        Assert.True(EmailAddress.TryCreate(identityUser.Email, out var email));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            new ProgramUserId(identityUser.ProgramUserId),
            email,
            "Active",
            "Administrator",
            identityUser.Id,
            DateTimeOffset.UtcNow,
            out var programUser));
        Assert.NotNull(programUser);
        context.ProgramUsers.Add(programUser);
        Assert.True(Role.TryCreate(RoleId.New(), "Dispatcher", false, DateTimeOffset.UtcNow, out var role));
        context.ProgramRoles.Add(role!);
        context.ProgramUserRoles.Add(new ProgramUserRole(programUser.Id, role!.Id, DateTimeOffset.UtcNow, null));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        var originalStamp = await userManager.GetSecurityStampAsync(identityUser).ConfigureAwait(true);
        var sessionValidator = new IdentitySessionValidator(userManager, context);
        Assert.True(await sessionValidator.IsValidAsync(
            identityUser.Id, originalStamp, false, cancellationToken).ConfigureAwait(true));

        var permissionCacheInvalidator = new PermissionCacheInvalidator(context, userManager);
        var roleInvalidationResult = await permissionCacheInvalidator
            .InvalidateRoleAsync(role.Id, cancellationToken)
            .ConfigureAwait(true);
        Assert.True(roleInvalidationResult.IsSuccess);
        Assert.False(await sessionValidator.IsValidAsync(
            identityUser.Id, originalStamp, false, cancellationToken).ConfigureAwait(true));
        var roleChangeStamp = await userManager.GetSecurityStampAsync(identityUser).ConfigureAwait(true);
        Assert.NotEqual(originalStamp, roleChangeStamp);
        Assert.True(await sessionValidator.IsValidAsync(
            identityUser.Id, roleChangeStamp, false, cancellationToken).ConfigureAwait(true));

        var assignmentInvalidationResult = await permissionCacheInvalidator
            .InvalidateProgramUserAsync(programUser.Id, cancellationToken)
            .ConfigureAwait(true);
        Assert.True(assignmentInvalidationResult.IsSuccess);
        Assert.False(await sessionValidator.IsValidAsync(
            identityUser.Id, roleChangeStamp, false, cancellationToken).ConfigureAwait(true));
        var assignmentChangeStamp = await userManager.GetSecurityStampAsync(identityUser).ConfigureAwait(true);
        Assert.NotEqual(roleChangeStamp, assignmentChangeStamp);
        Assert.True(await sessionValidator.IsValidAsync(
            identityUser.Id, assignmentChangeStamp, false, cancellationToken).ConfigureAwait(true));

        var lockResult = await new ProgramUserIdentityService(userManager)
            .SetAccountLockedAsync(identityUser.Id, true, cancellationToken)
            .ConfigureAwait(true);

        Assert.True(lockResult.IsSuccess);
        Assert.False(await sessionValidator.IsValidAsync(
            identityUser.Id, assignmentChangeStamp, false, cancellationToken).ConfigureAwait(true));
        Assert.True(await userManager.GetLockoutEndDateAsync(identityUser).ConfigureAwait(true) > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Invitation_status_blocks_protected_access_until_the_invitation_is_accepted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddIdentityConfiguration(new ConfigurationBuilder().AddInMemoryCollection().Build());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUserId = Guid.NewGuid();
        var programUserId = ProgramUserId.New();
        var identityUser = new SanAppIdentityUser
        {
            Id = identityUserId,
            ProgramUserId = programUserId.Value,
            UserName = "invited-user@example.org",
            Email = "invited-user@example.org",
            EmailConfirmed = false
        };
        Assert.True((await userManager.CreateAsync(identityUser).ConfigureAwait(true)).Succeeded);
        Assert.True(EmailAddress.TryCreate(identityUser.Email, out var email));
        Assert.True(ProgramUser.TryCreate(
            programUserId, email, "Invited", "User", identityUserId, DateTimeOffset.UtcNow, out var programUser));
        Assert.NotNull(programUser);
        var invitation = programUser.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72));
        Assert.NotNull(invitation);
        context.ProgramUsers.Add(programUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        var securityStamp = await userManager.GetSecurityStampAsync(identityUser).ConfigureAwait(true);
        var sessionValidator = new IdentitySessionValidator(userManager, context);

        Assert.False(await sessionValidator.IsValidAsync(
            identityUserId, securityStamp, false, cancellationToken).ConfigureAwait(true));
        Assert.True(programUser.MarkInvitationSent(invitation.Id, DateTimeOffset.UtcNow));
        Assert.True(programUser.AcceptInvitation(invitation.Id, DateTimeOffset.UtcNow));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        Assert.True(await sessionValidator.IsValidAsync(
            identityUserId, securityStamp, false, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task Deleting_identity_account_rejects_the_existing_session_on_the_next_validation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddIdentityConfiguration(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(true);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<SanAppIdentityUser>>();
        var identityUserId = Guid.NewGuid();
        var identityUser = new SanAppIdentityUser
        {
            Id = identityUserId,
            ProgramUserId = ProgramUserId.New().Value,
            UserName = "deleting-admin@example.org",
            Email = "deleting-admin@example.org",
            EmailConfirmed = true
        };
        Assert.True((await userManager.CreateAsync(identityUser).ConfigureAwait(true)).Succeeded);
        Assert.True(EmailAddress.TryCreate(identityUser.Email, out var email));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            new ProgramUserId(identityUser.ProgramUserId), email, "Deleting", "Administrator",
            identityUserId, DateTimeOffset.UtcNow, out var programUser));
        context.ProgramUsers.Add(programUser!);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        var securityStamp = await userManager.GetSecurityStampAsync(identityUser).ConfigureAwait(true);
        var sessionValidator = new IdentitySessionValidator(userManager, context);
        Assert.True(await sessionValidator.IsValidAsync(
            identityUserId, securityStamp, false, cancellationToken).ConfigureAwait(true));

        var result = await new ProgramUserIdentityService(userManager)
            .DeleteUserAsync(identityUserId, cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.False(await sessionValidator.IsValidAsync(
            identityUserId, securityStamp, false, cancellationToken).ConfigureAwait(true));
    }
}
