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

public sealed class DeleteProgramUserTests
{
    [Fact]
    public async Task Delete_handler_removes_identity_and_domain_user_inside_invariant_transaction()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var repository = new Mock<IRepository<ProgramUser>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        repository.Setup(service => service.Remove(user));
        var identityService = new Mock<IProgramUserIdentityService>();
        identityService.Setup(service => service.DeleteUserAsync(user.IdentityUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var invariantRepository = new Mock<IAdministratorInvariantRepository>();
        invariantRepository.Setup(service => service.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        invariantRepository.Setup(service => service.GetAccessSnapshotAsync(
                user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 1, false));
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(service => service.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        var handler = new DeleteProgramUserCommandHandler(
            authorization.Object,
            repository.Object,
            identityService.Object,
            new AdministratorInvariant(new AdministratorAccessPolicy(), invariantRepository.Object, unitOfWork.Object));

        var result = await handler.Handle(new DeleteProgramUserCommand(user.Id.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        repository.Verify(service => service.Remove(user), Times.Once);
        identityService.Verify(service => service.DeleteUserAsync(
            user.IdentityUserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_handler_rejects_the_last_active_administrator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var identityService = new Mock<IProgramUserIdentityService>();
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var invariantRepository = new Mock<IAdministratorInvariantRepository>();
        invariantRepository.Setup(service => service.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        invariantRepository.Setup(service => service.GetAccessSnapshotAsync(
                user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 1, true));
        var repository = new Mock<IRepository<ProgramUser>>();
        var handler = new DeleteProgramUserCommandHandler(
            authorization.Object,
            repository.Object,
            identityService.Object,
            new AdministratorInvariant(
                new AdministratorAccessPolicy(), invariantRepository.Object, CreateUnitOfWork().Object));

        var result = await handler.Handle(new DeleteProgramUserCommand(user.Id.Value), cancellationToken)
            .ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Administrator.LastAccountRequired");
        identityService.Verify(service => service.DeleteUserAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(service => service.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static ProgramUser CreateUser()
    {
        Assert.True(EmailAddress.TryCreate("admin@example.org", out var email));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            ProgramUserId.New(), email, "Admin", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user));
        Assert.NotNull(user);
        return user;
    }
}
