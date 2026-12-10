using SanApp.Domain.Roles;

namespace SanApp.Application.Roles;

public sealed record RoleDetailsResult(
    Guid Id,
    string Name,
    bool IsSystemProtected,
    IReadOnlyList<string> PermissionKeys,
    int AssignedUserCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc)
{
    public static RoleDetailsResult From(Role role, int assignedUserCount = 0) => new(
        role.Id.Value,
        role.Name,
        role.IsSystemProtected,
        role.PermissionGrants.Select(grant => grant.PermissionKey.Value).Order(StringComparer.Ordinal).ToArray(),
        assignedUserCount,
        role.CreatedAtUtc,
        role.UpdatedAtUtc);
}
