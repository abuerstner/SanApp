using SanApp.Domain.Common;
using SanApp.Domain.Permissions;

namespace SanApp.Domain.Roles.Events;

public sealed record RolePermissionRevokedDomainEvent(RoleId RoleId, PermissionKey PermissionKey) : DomainEvent;
