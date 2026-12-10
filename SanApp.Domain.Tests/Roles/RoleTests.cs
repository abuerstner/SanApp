using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using Xunit;

namespace SanApp.Domain.Tests.Roles;

public sealed class RoleTests
{
    private static readonly DateTimeOffset CreatedAtUtc = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Role_names_normalize_to_the_same_value_for_uniqueness_checks()
    {
        Assert.True(Role.TryCreate(RoleId.New(), " Team Lead ", false, CreatedAtUtc, out var firstRole));
        Assert.True(Role.TryCreate(RoleId.New(), "team lead", false, CreatedAtUtc, out var secondRole));

        Assert.NotNull(firstRole);
        Assert.NotNull(secondRole);
        Assert.Equal("Team Lead", firstRole.Name);
        Assert.Equal(firstRole.NormalizedName, secondRole.NormalizedName);
    }

    [Fact]
    public void Protected_administrator_cannot_be_renamed_revoked_or_deleted()
    {
        Assert.True(PermissionKey.TryCreate("Users.View", out var permissionKey));
        Assert.NotNull(permissionKey);
        Assert.True(Role.TryCreate(RoleId.New(), "Administrator", true, CreatedAtUtc, out var role));
        Assert.NotNull(role);
        Assert.True(role.GrantPermission(permissionKey, CreatedAtUtc));

        Assert.False(role.Rename("Renamed Administrator", CreatedAtUtc.AddMinutes(1)));
        Assert.False(role.RevokePermission(permissionKey, CreatedAtUtc.AddMinutes(1)));
        Assert.False(role.CanDelete(0));
        Assert.Equal("Administrator", role.Name);
        Assert.Single(role.PermissionGrants);
    }

    [Fact]
    public void Role_can_be_deleted_only_when_no_users_are_assigned()
    {
        Assert.True(Role.TryCreate(RoleId.New(), "Dispatcher", false, CreatedAtUtc, out var role));
        Assert.NotNull(role);

        Assert.False(role.CanDelete(1));
        Assert.True(role.CanDelete(0));
    }
}
