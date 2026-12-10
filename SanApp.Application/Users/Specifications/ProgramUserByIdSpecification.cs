using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users.Specifications;

public sealed class ProgramUserByIdSpecification : Specification<ProgramUser>
{
    public ProgramUserByIdSpecification(ProgramUserId id) => ApplyCriteria(user => user.Id == id);
}
