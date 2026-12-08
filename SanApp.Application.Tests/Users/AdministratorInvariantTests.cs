using Moq;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Users;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Users;

public sealed class AdministratorInvariantTests
{
    [Fact]
    public async Task ExecuteIfAdministratorAccessRemains_rejects_removing_last_active_administrator()
    {
        var userId = ProgramUserId.New();
        var repository = new Mock<IAdministratorInvariantRepository>();
        repository.Setup(item => item.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        repository.Setup(item => item.GetAccessSnapshotAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 1, true));
        var unitOfWork = CreateUnitOfWorkMock();
        var invariant = new AdministratorInvariant(new AdministratorAccessPolicy(), repository.Object, unitOfWork.Object);
        var mutationExecuted = false;

        var result = await invariant.ExecuteIfAdministratorAccessRemainsAsync(
            userId,
            _ =>
            {
                mutationExecuted = true;
                return Task.FromResult(OperationResult.Success());
            },
            CancellationToken.None).ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Equal("Administrator.LastAccountRequired", Assert.Single(result.Errors).Code);
        Assert.False(mutationExecuted);
    }

    [Fact]
    public async Task ExecuteIfAdministratorAccessRemains_runs_mutation_when_another_active_administrator_remains()
    {
        var userId = ProgramUserId.New();
        var repository = new Mock<IAdministratorInvariantRepository>();
        repository.Setup(item => item.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        repository.Setup(item => item.GetAccessSnapshotAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 2, true));
        var unitOfWork = CreateUnitOfWorkMock();
        var invariant = new AdministratorInvariant(new AdministratorAccessPolicy(), repository.Object, unitOfWork.Object);
        var mutationExecuted = false;

        var result = await invariant.ExecuteIfAdministratorAccessRemainsAsync(
            userId,
            _ =>
            {
                mutationExecuted = true;
                return Task.FromResult(OperationResult.Success());
            },
            CancellationToken.None).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.True(mutationExecuted);
    }

    private static Mock<IUnitOfWork> CreateUnitOfWorkMock()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(item => item.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken cancellationToken) =>
                operation(cancellationToken));
        return unitOfWork;
    }
}
