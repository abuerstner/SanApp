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

public sealed class ProgramUserQueryAndUpdateTests
{
    [Fact]
    public async Task Update_handler_changes_profile_after_permission_check()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var users = new Mock<IRepository<ProgramUser>>();
        users.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        var handler = new UpdateProgramUserCommandHandler(authorization.Object, users.Object, unitOfWork.Object);

        var result = await handler.Handle(
            new UpdateProgramUserCommand(user.Id.Value, "Grace", "Hopper"),
            cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("Grace", result.Value.FirstName);
        Assert.Equal("Hopper", result.Value.LastName);
        Assert.Equal("Grace Hopper", user.FullName);
    }

    [Fact]
    public async Task List_handler_requires_view_permission_and_returns_specified_page()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersView,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var users = new Mock<IRepository<ProgramUser>>();
        var expectedUsers = new[] { CreateUser() };
        users.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedUsers);
        var handler = new GetProgramUsersQueryHandler(authorization.Object, users.Object);

        var result = await handler.Handle(new GetProgramUsersQuery(2, 10), cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.PageNumber);
        Assert.Equal(10, result.Value.PageSize);
        Assert.Equal(expectedUsers[0].Id.Value, Assert.Single(result.Value.Users).Id);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.UsersView,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    private static ProgramUser CreateUser()
    {
        Assert.True(EmailAddress.TryCreate("user@example.com", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Original", "Name", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user));
        Assert.NotNull(user);
        return user;
    }
}
