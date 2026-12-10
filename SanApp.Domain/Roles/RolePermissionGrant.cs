using SanApp.Domain.Permissions;

namespace SanApp.Domain.Roles;

public sealed record RolePermissionGrant(RoleId RoleId, PermissionKey PermissionKey, DateTimeOffset GrantedAtUtc);
