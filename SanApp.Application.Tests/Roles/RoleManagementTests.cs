using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Roles;
using SanApp.Application.Users;
using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Roles;

public sealed class RoleManagementTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Create_role_requires_management_permission_and_persists_role()
    {
        var authorization = CreateAuthorization(PermissionCatalog.RolesManage);
        var roles = new Mock<IRepository<Role>>();
        roles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Role?)null);
        roles.Setup(repository => repository.AddAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var handler = new CreateRoleCommandHandler(authorization.Object, roles.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new CreateRoleCommand("Dienstleitung"), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal("Dienstleitung", Assert.IsType<RoleDetailsResult>(result.Value).Name);
        roles.Verify(repository => repository.AddAsync(It.Is<Role>(role => role.Name == "Dienstleitung"), It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(service => service.EnsurePermissionAsync(PermissionCatalog.RolesManage, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_role_is_rejected_without_management_permission()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.RolesManage, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "Authorization.Forbidden", "Die erforderliche Berechtigung fehlt.", ResultErrorType.Forbidden)));
        var roles = new Mock<IRepository<Role>>();
        var handler = new CreateRoleCommandHandler(authorization.Object, roles.Object, CreateUnitOfWork().Object);

        var result = await handler.Handle(new CreateRoleCommand("Dienstleitung"), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Type == ResultErrorType.Forbidden);
        roles.Verify(repository => repository.AddAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_role_rejects_assigned_and_system_protected_roles()
    {
        var userRole = new ProgramUserRole(ProgramUserId.New(), RoleId.New(), Now, null);
        var role = CreateRole("Dispatcher");
        var roles = new Mock<IRepository<Role>>();
        roles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(role);
        var assignments = new Mock<IRepository<ProgramUserRole>>();
        assignments.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<ProgramUserRole>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ProgramUserRole>)[userRole]);
        var handler = new DeleteRoleCommandHandler(
            CreateAuthorization(PermissionCatalog.RolesManage).Object,
            roles.Object,
            assignments.Object,
            CreateUnitOfWork().Object);

        var assignedResult = await handler.Handle(new DeleteRoleCommand(role.Id.Value), CancellationToken.None)
            .ConfigureAwait(true);
        var protectedRole = CreateRole("Administrator", true);
        roles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(protectedRole);
        assignments.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<ProgramUserRole>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ProgramUserRole>());
        var protectedResult = await handler.Handle(new DeleteRoleCommand(protectedRole.Id.Value), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.Contains(assignedResult.Errors, error => error.Code == "Roles.CannotDelete");
        Assert.Contains(protectedResult.Errors, error => error.Code == "Roles.CannotDelete");
        roles.Verify(repository => repository.Remove(It.IsAny<Role>()), Times.Never);
    }

    [Fact]
    public async Task Removing_last_active_administrator_assignment_is_rejected()
    {
        var userId = ProgramUserId.New();
        var adminRole = CreateRole("Administrator", true);
        var roles = new Mock<IRepository<Role>>();
        roles.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Role>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(adminRole);
        var assignments = new Mock<IRepository<ProgramUserRole>>();
        assignments.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUserRole>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProgramUserRole(userId, adminRole.Id, Now, null));
        var invariantRepository = new Mock<IAdministratorInvariantRepository>();
        invariantRepository.Setup(repository => repository.AcquireMutationLockAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        invariantRepository.Setup(repository => repository.GetAccessSnapshotAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdministratorAccessSnapshot(true, 1, true));
        var unitOfWork = CreateUnitOfWork();
        var handler = new RemoveRoleFromUserCommandHandler(
            CreateAuthorization(PermissionCatalog.RolesManage).Object,
            assignments.Object,
            roles.Object,
            new AdministratorInvariant(new AdministratorAccessPolicy(), invariantRepository.Object, unitOfWork.Object),
            Mock.Of<IPermissionCacheInvalidator>(),
            unitOfWork.Object);

        var result = await handler.Handle(
                new RemoveRoleFromUserCommand(userId.Value, adminRole.Id.Value), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Administrator.LastAccountRequired");
        assignments.Verify(repository => repository.Remove(It.IsAny<ProgramUserRole>()), Times.Never);
        invariantRepository.Verify(repository => repository.AcquireMutationLockAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Concurrent_administrator_removals_are_serialized_and_preserve_one_active_account()
    {
        var repository = new ConcurrentAdministratorRepository(ProgramUserId.New(), ProgramUserId.New());
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) =>
            {
                try
                {
                    return await operation(token).ConfigureAwait(false);
                }
                finally
                {
                    repository.ReleaseMutationLock();
                }
            });
        var invariant = new AdministratorInvariant(new AdministratorAccessPolicy(), repository, unitOfWork.Object);
        async Task<OperationResult> Remove(ProgramUserId id) =>
            await invariant.ExecuteIfAdministratorAccessRemainsAsync(
                id,
                _ =>
                {
                    repository.RemoveActiveAdministrator(id);
                    return Task.FromResult(OperationResult.Success());
                }, CancellationToken.None).ConfigureAwait(false);

        var results = await Task.WhenAll(repository.ActiveIds.Select(Remove)).ConfigureAwait(true);

        Assert.Single(results, result => result.IsSuccess);
        Assert.Single(results, result => !result.IsSuccess && result.Errors.Any(error => error.Code == "Administrator.LastAccountRequired"));
        Assert.Single(repository.ActiveIds);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorization(string permission)
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(permission, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }

    private static Role CreateRole(string name, bool isProtected = false)
    {
        Assert.True(Role.TryCreate(RoleId.New(), name, isProtected, Now, out var role));
        Assert.NotNull(role);
        return role;
    }

    private sealed class ConcurrentAdministratorRepository(params ProgramUserId[] administratorIds)
        : IAdministratorInvariantRepository
    {
        private readonly SemaphoreSlim _mutationLock = new(1, 1);
        private readonly HashSet<ProgramUserId> _activeIds = [.. administratorIds];

        public IReadOnlyCollection<ProgramUserId> ActiveIds => _activeIds;

        public Task AcquireMutationLockAsync(CancellationToken cancellationToken = default) =>
            _mutationLock.WaitAsync(cancellationToken);

        public Task<AdministratorAccessSnapshot> GetAccessSnapshotAsync(
            ProgramUserId targetProgramUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AdministratorAccessSnapshot(true, _activeIds.Count, _activeIds.Contains(targetProgramUserId)));

        public void RemoveActiveAdministrator(ProgramUserId programUserId) => _activeIds.Remove(programUserId);

        public void ReleaseMutationLock() => _mutationLock.Release();
    }
}
