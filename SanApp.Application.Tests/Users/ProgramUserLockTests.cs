using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Users;

public sealed class ProgramUserLockTests
{
    [Fact]
    public async Task Lock_handler_updates_domain_and_identity_session_state()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser(ProgramUserStatus.Active);
        var repository = CreateRepository(user);
        var authorization = CreateAuthorization();
        var identityService = new Mock<IProgramUserIdentityService>();
        identityService.Setup(service => service.SetAccountLockedAsync(
                user.IdentityUserId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var administratorRepository = CreateAdministratorRepository(new AdministratorAccessSnapshot(true, 2, true));
        var handler = new LockProgramUserCommandHandler(
            authorization.Object,
            repository.Object,
            identityService.Object,
            CreateAdministratorInvariant(administratorRepository.Object));

        var result = await handler.Handle(new LockProgramUserCommand(user.Id.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProgramUserStatus.Locked, user.Status);
        identityService.Verify(service => service.SetAccountLockedAsync(
            user.IdentityUserId, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Lock_handler_rejects_removing_the_last_active_administrator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser(ProgramUserStatus.Active);
        var repository = CreateRepository(user);
        var identityService = new Mock<IProgramUserIdentityService>();
        var handler = new LockProgramUserCommandHandler(
            CreateAuthorization().Object,
            repository.Object,
            identityService.Object,
            CreateAdministratorInvariant(CreateAdministratorRepository(
                new AdministratorAccessSnapshot(true, 1, true)).Object));

        var result = await handler.Handle(new LockProgramUserCommand(user.Id.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Administrator.LastAccountRequired");
        Assert.Equal(ProgramUserStatus.Active, user.Status);
        identityService.Verify(service => service.SetAccountLockedAsync(
            It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Unlock_handler_restores_domain_and_identity_access()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser(ProgramUserStatus.Active);
        Assert.True(user.Lock(DateTimeOffset.UtcNow));
        var identityService = new Mock<IProgramUserIdentityService>();
        identityService.Setup(service => service.SetAccountLockedAsync(
                user.IdentityUserId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var unitOfWork = TransactionalUnitOfWork();
        var handler = new UnlockProgramUserCommandHandler(
            CreateAuthorization().Object,
            CreateRepository(user).Object,
            identityService.Object,
            unitOfWork.Object);

        var result = await handler.Handle(new UnlockProgramUserCommand(user.Id.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProgramUserStatus.Active, user.Status);
        identityService.Verify(service => service.SetAccountLockedAsync(
            user.IdentityUserId, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<IRepository<ProgramUser>> CreateRepository(ProgramUser user)
    {
        var repository = new Mock<IRepository<ProgramUser>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        return repository;
    }

    private static Mock<IAdministratorInvariantRepository> CreateAdministratorRepository(
        AdministratorAccessSnapshot snapshot)
    {
        var repository = new Mock<IAdministratorInvariantRepository>();
        repository.Setup(service => service.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        repository.Setup(service => service.GetAccessSnapshotAsync(
                It.IsAny<ProgramUserId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);
        return repository;
    }

    private static AdministratorInvariant CreateAdministratorInvariant(IAdministratorInvariantRepository repository) =>
        new(new AdministratorAccessPolicy(), repository, TransactionalUnitOfWork().Object);

    private static Mock<IUnitOfWork> TransactionalUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(service => service.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static ProgramUser CreateUser(ProgramUserStatus status)
    {
        Assert.True(EmailAddress.TryCreate("admin@example.org", out var email));
        var created = status == ProgramUserStatus.Active
            ? ProgramUser.TryCreateBootstrapAdministrator(
                ProgramUserId.New(), email, "Admin", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user)
            : ProgramUser.TryCreate(
                ProgramUserId.New(), email, "Admin", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out user);
        Assert.True(created);
        Assert.NotNull(user);
        if (status == ProgramUserStatus.Locked)
        {
            Assert.True(user.Lock(DateTimeOffset.UtcNow));
        }

        return user;
    }
}
