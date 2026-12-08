using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Roles;

public sealed class RoleByIdSpecification : Specification<Role>
{
    public RoleByIdSpecification(RoleId roleId)
    {
        ApplyCriteria(role => role.Id == roleId);
        AddInclude(role => role.PermissionGrants);
    }
}
