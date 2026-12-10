using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class ProgramUserRolesByRoleSpecification : Specification<ProgramUserRole>
{
    public ProgramUserRolesByRoleSpecification(RoleId roleId) => ApplyCriteria(userRole => userRole.RoleId == roleId);
}
