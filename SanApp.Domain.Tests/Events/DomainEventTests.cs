using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using Xunit;

namespace SanApp.Domain.Tests.Events;

public sealed class DomainEventTests
{
    [Fact]
    public void Aggregate_records_and_clears_domain_events()
    {
        Assert.True(PermissionKey.TryCreate("Users.View", out var permissionKey));
        Assert.True(Role.TryCreate(RoleId.New(), "Dispatcher", false, DateTimeOffset.UtcNow, out var role));
        Assert.NotNull(role);

        Assert.True(role.GrantPermission(permissionKey!, DateTimeOffset.UtcNow));

        var domainEvent = Assert.Single(role.DomainEvents);
        Assert.True(domainEvent.OccurredAtUtc <= DateTimeOffset.UtcNow);

        role.ClearDomainEvents();

        Assert.Empty(role.DomainEvents);
    }
}
