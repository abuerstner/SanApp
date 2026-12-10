using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Domain.Tests.Users;

public sealed class AdministratorAccessPolicyTests
{
    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, true, true)]
    [InlineData(1, false, true)]
    [InlineData(0, true, false)]
    public void CanRemoveAdministratorAccess_preserves_one_active_administrator(
        int activeAdministratorCount,
        bool targetIsActiveAdministrator,
        bool expected)
    {
        var policy = new AdministratorAccessPolicy();

        var actual = policy.CanRemoveAdministratorAccess(activeAdministratorCount, targetIsActiveAdministrator);

        Assert.Equal(expected, actual);
    }
}
