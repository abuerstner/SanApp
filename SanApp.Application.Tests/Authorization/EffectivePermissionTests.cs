using SanApp.Application.Authorization;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using Xunit;

namespace SanApp.Application.Tests.Authorization;

public sealed class EffectivePermissionTests
{
    private static readonly DateTimeOffset GrantedAtUtc = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Effective_permissions_are_the_union_of_all_assigned_role_grants()
    {
        var firstPermission = PermissionKey.FromStoredValue("Users.View");
        var secondPermission = PermissionKey.FromStoredValue("Roles.Manage");
        var firstRole = CreateRole("User Manager");
        var secondRole = CreateRole("Role Manager");
        Assert.True(firstRole.GrantPermission(firstPermission, GrantedAtUtc));
        Assert.True(secondRole.GrantPermission(firstPermission, GrantedAtUtc));
        Assert.True(secondRole.GrantPermission(secondPermission, GrantedAtUtc));

        var effectivePermissions = EffectivePermissionCalculator.Calculate([firstRole, secondRole]);

        Assert.Equal(new HashSet<string>(["Users.View", "Roles.Manage"], StringComparer.Ordinal), effectivePermissions);
    }

    [Fact]
    public void Effective_permissions_contain_no_deny_entries()
    {
        var role = CreateRole("User Manager");
        Assert.True(role.GrantPermission(PermissionKey.FromStoredValue("Users.View"), GrantedAtUtc));

        var effectivePermissions = EffectivePermissionCalculator.Calculate([role]);

        Assert.Equal(new HashSet<string>(["Users.View"], StringComparer.Ordinal), effectivePermissions);
        Assert.DoesNotContain(effectivePermissions, permission => permission.StartsWith("!", StringComparison.Ordinal));
    }

    private static Role CreateRole(string name)
    {
        Assert.True(Role.TryCreate(RoleId.New(), name, false, GrantedAtUtc, out var role));
        Assert.NotNull(role);
        return role;
    }
}
