using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Common;
using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Events;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using SanApp.Infrastructure.Persistence.Repositories;
using SanApp.Infrastructure.Persistence.Specifications;
using Xunit;

namespace SanApp.Infrastructure.Tests.Identity;

public sealed class UserAccountDeletionTests
{
    [Fact]
    public async Task Delete_removes_identity_profile_role_assignments_and_invitations()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken).ConfigureAwait(true);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();
        services.AddIdentityConfiguration(configuration);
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
            UserName = "user@example.org",
            Email = "user@example.org",
            EmailConfirmed = false,
            LockoutEnabled = true
        };
        Assert.True((await userManager.CreateAsync(identityUser).ConfigureAwait(true)).Succeeded);
        Assert.True(EmailAddress.TryCreate(identityUser.Email, out var email));
        Assert.True(ProgramUser.TryCreate(
            programUserId,
            email,
            "Test",
            "User",
            identityUserId,
            DateTimeOffset.UtcNow,
            out var programUser));
        Assert.NotNull(programUser);
        Assert.NotNull(programUser.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72)));
        Assert.True(Role.TryCreate(RoleId.New(), "Temporary", false, DateTimeOffset.UtcNow, out var role));
        Assert.NotNull(role);
        context.ProgramUsers.Add(programUser);
        context.ProgramRoles.Add(role);
        context.ProgramUserRoles.Add(new ProgramUserRole(programUserId, role.Id, DateTimeOffset.UtcNow, null));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var invariantRepository = new Mock<IAdministratorInvariantRepository>();
        invariantRepository.Setup(repository => repository.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        invariantRepository.Setup(repository => repository.GetAccessSnapshotAsync(
                programUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 1, false));
        var eventDispatcher = new Mock<IDomainEventDispatcher>();
        eventDispatcher.Setup(dispatcher => dispatcher.DispatchAsync(
                It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var unitOfWork = new EfUnitOfWork(context, eventDispatcher.Object);
        var repository = new EfRepository<ProgramUser>(context, new SpecificationEvaluator());
        var handler = new DeleteProgramUserCommandHandler(
            authorization.Object,
            repository,
            new ProgramUserIdentityService(userManager),
            new AdministratorInvariant(new AdministratorAccessPolicy(), invariantRepository.Object, unitOfWork));

        var result = await handler.Handle(new DeleteProgramUserCommand(programUserId.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, await context.ProgramUsers.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await context.Users.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await context.ProgramUserRoles.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await context.UserInvitations.CountAsync(cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await context.ProgramRoles.CountAsync(cancellationToken).ConfigureAwait(true));
    }
}
