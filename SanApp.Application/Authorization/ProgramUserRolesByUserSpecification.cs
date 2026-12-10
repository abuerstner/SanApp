using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Authorization;

public sealed class ProgramUserRolesByUserSpecification : Specification<ProgramUserRole>
{
    public ProgramUserRolesByUserSpecification(ProgramUserId programUserId) =>
        ApplyCriteria(userRole => userRole.ProgramUserId == programUserId);
}
