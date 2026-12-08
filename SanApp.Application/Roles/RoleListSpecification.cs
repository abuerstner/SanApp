using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Roles;

public sealed class RoleListSpecification : Specification<Role>
{
    public RoleListSpecification() => AddInclude(role => role.PermissionGrants);
}
