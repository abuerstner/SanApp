using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class ProgramUserRoleByPairSpecification : Specification<ProgramUserRole>
{
    public ProgramUserRoleByPairSpecification(ProgramUserId programUserId, RoleId roleId) =>
        ApplyCriteria(userRole => userRole.ProgramUserId == programUserId && userRole.RoleId == roleId);
}
