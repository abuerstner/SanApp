using Microsoft.EntityFrameworkCore;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class PersistenceModelTests
{
    [Fact]
    public void Model_has_unique_identity_email_and_program_user_link()
    {
        using var context = CreateContext();
        var user = context.Model.FindEntityType(typeof(SanAppIdentityUser));

        Assert.NotNull(user);
        Assert.Contains(user.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanAppIdentityUser.NormalizedEmail)));
        Assert.Contains(user.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanAppIdentityUser.ProgramUserId)));
    }

    [Fact]
    public void Model_enforces_unique_normalized_role_names()
    {
        using var context = CreateContext();
        var role = context.Model.FindEntityType(typeof(SanApp.Domain.Roles.Role));

        Assert.NotNull(role);
        Assert.Contains(role.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanApp.Domain.Roles.Role.NormalizedName)));
    }

    [Fact]
    public void Model_enforces_unique_permission_keys_and_composite_assignment_keys()
    {
        using var context = CreateContext();
        var permission = context.Model.FindEntityType(typeof(SanApp.Domain.Permissions.Permission));
        var grant = context.Model.FindEntityType(typeof(SanApp.Domain.Roles.RolePermissionGrant));
        var userRole = context.Model.FindEntityType(typeof(SanApp.Domain.Users.ProgramUserRole));

        Assert.NotNull(permission);
        Assert.Contains(permission.GetIndexes(), index =>
            index.IsUnique && index.Properties.Any(property => property.Name == nameof(SanApp.Domain.Permissions.Permission.Key)));
        Assert.NotNull(grant);
        Assert.Equal(
            [nameof(SanApp.Domain.Roles.RolePermissionGrant.RoleId), nameof(SanApp.Domain.Roles.RolePermissionGrant.PermissionKey)],
            grant.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.NotNull(userRole);
        Assert.Equal(
            [nameof(SanApp.Domain.Users.ProgramUserRole.ProgramUserId), nameof(SanApp.Domain.Users.ProgramUserRole.RoleId)],
            userRole.FindPrimaryKey()!.Properties.Select(property => property.Name));
    }

    [Fact]
    public void Model_includes_domain_persistence_configurations()
    {
        using var context = CreateContext();
        var model = context.Model;

        Assert.NotNull(model.FindEntityType("SanApp.Domain.Users.ProgramUser"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Roles.Role"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Permissions.Permission"));
        Assert.NotNull(model.FindEntityType("SanApp.Domain.Users.ProgramUserRole"));
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=sanapp;Username=test;Password=test")
            .Options;
        return new AppDbContext(options);
    }
}
