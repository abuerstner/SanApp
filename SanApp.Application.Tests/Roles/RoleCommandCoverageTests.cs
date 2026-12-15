using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Roles;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Roles;

public sealed class RoleCommandCoverageTests
{
    [Fact]
    public async Task Assign_role_checks_targets_and_records_assigning_user()
    {
        var user = CreateUser();
        var assigningUser = CreateUser();
        var role = CreateRole("Dispatcher");
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(PermissionCatalog.RolesManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        authorization.Setup(service => service.GetActiveProgramUserAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<ProgramUser>.Success(assigningUser));
        var users = new Mock<IRepository<ProgramUser>>();
        users.Setup(repository => repository.FirstOrDefaultAsync(It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        var roles = new Mock<IRepository<Role>>();
        roles.Setup(repository => repository.FirstOrDefaultAsync(It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(role);
        var assignments = new Mock<IRepository<ProgramUserRole>>();
        assignments.Setup(repository => repository.FirstOrDefaultAsync(It.IsAny<Specification<ProgramUserRole>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProgramUserRole?)null);
        assignments.Setup(repository => repository.AddAsync(It.IsAny<ProgramUserRole>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var invalidator = CreateInvalidator();
        var handler = new AssignRoleToUserCommandHandler(
            authorization.Object, users.Object, roles.Object, assignments.Object, invalidator.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(
                new AssignRoleToUserCommand(user.Id.Value, role.Id.Value), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        assignments.Verify(repository => repository.AddAsync(
            It.Is<ProgramUserRole>(assignment => assignment.ProgramUserId == user.Id
                && assignment.RoleId == role.Id && assignment.AssignedByUserId == assigningUser.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        invalidator.Verify(service => service.InvalidateProgramUserAsync(user.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Permission_grant_and_revoke_mutate_only_catalog_permissions()
    {
        var role = CreateRole("Dispatcher");
        var roles = new Mock<IRepository<Role>>();
        roles.Setup(repository => repository.FirstOrDefaultAsync(It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(role);
        var invalidator = CreateInvalidator();
        var grant = new GrantPermissionToRoleCommandHandler(
            CreateAuthorization(PermissionCatalog.PermissionsManage).Object, roles.Object, invalidator.Object, CreateUnitOfWork().Object);
        var revoke = new RevokePermissionFromRoleCommandHandler(
            CreateAuthorization(PermissionCatalog.PermissionsManage).Object, roles.Object, invalidator.Object, CreateUnitOfWork().Object);

        var grantResult = await grant.Handle(
                new GrantPermissionToRoleCommand(role.Id.Value, PermissionCatalog.UsersView), CancellationToken.None)
            .ConfigureAwait(true);
        var revokeResult = await revoke.Handle(
                new RevokePermissionFromRoleCommand(role.Id.Value, PermissionCatalog.UsersView), CancellationToken.None)
            .ConfigureAwait(true);
        var invalidGrantResult = await grant.Handle(
                new GrantPermissionToRoleCommand(role.Id.Value, "Users.Delete"), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.True(grantResult.IsSuccess);
        Assert.True(revokeResult.IsSuccess);
        Assert.Empty(role.PermissionGrants);
        Assert.False(invalidGrantResult.IsSuccess);
        invalidator.Verify(service => service.InvalidateRoleAsync(role.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Permission_catalog_query_requires_view_permission_and_returns_catalog()
    {
        var handler = new GetPermissionsQueryHandler(CreateAuthorization(PermissionCatalog.PermissionsView).Object);

        var result = await handler.Handle(new GetPermissionsQuery(), CancellationToken.None).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        var permissions = Assert.IsType<PermissionListResult>(result.Value).Permissions;
        Assert.Equal(PermissionCatalog.All, permissions);
        Assert.Contains(permissions, permission => permission.Key == PermissionCatalog.MedicalDevicesView);
        Assert.Contains(permissions, permission => permission.Key == PermissionCatalog.MedicalDevicesManage);
        Assert.Contains(permissions, permission => permission.Key == PermissionCatalog.MedicalDevicesInspect);
        Assert.Contains(permissions, permission => permission.Key == PermissionCatalog.MedicalDevicesConfigure);
        Assert.Contains(permissions, permission => permission.Key == PermissionCatalog.MedicalDevicesNotifications);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(permission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<IPermissionCacheInvalidator> CreateInvalidator()
    {
        var invalidator = new Mock<IPermissionCacheInvalidator>();
        invalidator.Setup(service => service.InvalidateProgramUserAsync(It.IsAny<ProgramUserId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        invalidator.Setup(service => service.InvalidateRoleAsync(It.IsAny<RoleId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return invalidator;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static ProgramUser CreateUser()
    {
        Assert.True(EmailAddress.TryCreate($"{Guid.NewGuid():N}@example.org", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Test", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user));
        Assert.NotNull(user);
        return user;
    }

    private static Role CreateRole(string name)
    {
        Assert.True(Role.TryCreate(RoleId.New(), name, false, DateTimeOffset.UtcNow, out var role));
        Assert.NotNull(role);
        return role;
    }
}
