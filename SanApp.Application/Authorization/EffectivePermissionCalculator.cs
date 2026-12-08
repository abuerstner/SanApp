using System.Collections.Frozen;
using SanApp.Domain.Roles;

namespace SanApp.Application.Authorization;

public static class EffectivePermissionCalculator
{
    public static IReadOnlySet<string> Calculate(IEnumerable<Role> assignedRoles)
    {
        ArgumentNullException.ThrowIfNull(assignedRoles);

        return assignedRoles
            .SelectMany(role => role.PermissionGrants)
            .Select(grant => grant.PermissionKey.Value)
            .ToFrozenSet(StringComparer.Ordinal);
    }
}
