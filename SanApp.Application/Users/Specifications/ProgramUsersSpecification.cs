using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users.Specifications;

public sealed class ProgramUsersSpecification : Specification<ProgramUser>
{
    public ProgramUsersSpecification(ProgramUserStatus? status, int pageNumber, int pageSize)
    {
        if (status.HasValue)
        {
            ApplyCriteria(user => user.Status == status.Value);
        }

        ApplyOrderBy(users => users.OrderBy(user => user.LastName).ThenBy(user => user.FirstName));
        ApplyPaging(checked((pageNumber - 1) * pageSize), pageSize);
    }
}
