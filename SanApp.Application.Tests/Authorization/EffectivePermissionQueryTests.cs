using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Permissions;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Authorization;

public sealed class EffectivePermissionQueryTests
{
    [Fact]
    public async Task Handle_returns_union_of_all_active_role_grants()
    {
        var identityUserId = Guid.NewGuid();
        var programUser = CreateProgramUser(identityUserId);
        var firstRole = CreateRole("Dienstleitung", "Users.View");
        var secondRole = CreateRole("Verwaltung", "Roles.Manage");
        var context = new Mock<ICurrentUserContext>();
        context.Setup(item => item.GetIdentityUserIdAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(identityUserId);

        var programUsers = new Mock<IRepository<ProgramUser>>();
        programUsers.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(programUser);

        var assignments = new Mock<IRepository<ProgramUserRole>>();
        assignments.Setup(repository => repository.ListAsync(
                It.IsAny<Specification<ProgramUserRole>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<ProgramUserRole>)[
                new(programUser.Id, firstRole.Id, DateTimeOffset.UtcNow, null),
                new(programUser.Id, secondRole.Id, DateTimeOffset.UtcNow, null)
            ]);

        var roles = new Mock<IRepository<Role>>();
        roles.SetupSequence(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<Role>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(firstRole)
            .ReturnsAsync(secondRole);

        var handler = new GetCurrentUserPermissionsQueryHandler(
            context.Object,
            programUsers.Object,
            assignments.Object,
            roles.Object);

        var result = await handler.Handle(new GetCurrentUserPermissionsQuery(), CancellationToken.None)
            .ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(new HashSet<string>(["Users.View", "Roles.Manage"], StringComparer.Ordinal), result.Value);
    }

    private static ProgramUser CreateProgramUser(Guid identityUserId)
    {
        Assert.True(EmailAddress.TryCreate("user@example.org", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(),
            email,
            "Ada",
            "Beispiel",
            identityUserId,
            DateTimeOffset.UtcNow,
            out var user));
        Assert.NotNull(user);
        var invitation = user.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72));
        Assert.NotNull(invitation);
        Assert.True(user.MarkInvitationSent(invitation.Id, DateTimeOffset.UtcNow));
        Assert.True(user.AcceptInvitation(invitation.Id, DateTimeOffset.UtcNow));
        return user;
    }

    private static Role CreateRole(string name, string permissionKeyValue)
    {
        Assert.True(Role.TryCreate(RoleId.New(), name, false, DateTimeOffset.UtcNow, out var role));
        Assert.NotNull(role);
        Assert.True(PermissionKey.TryCreate(permissionKeyValue, out var permissionKey));
        Assert.NotNull(permissionKey);
        Assert.True(role.GrantPermission(permissionKey, DateTimeOffset.UtcNow));
        return role;
    }
}
