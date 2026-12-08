using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class AllProgramUsersSpecification : Specification<ProgramUser>
{
    public AllProgramUsersSpecification() =>
        ApplyOrderBy(users => users.OrderBy(user => user.LastName).ThenBy(user => user.FirstName));
}
