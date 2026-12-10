using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users.Specifications;

public sealed class ProgramUserByEmailSpecification : Specification<ProgramUser>
{
    public ProgramUserByEmailSpecification(EmailAddress email) => ApplyCriteria(user => user.Email == email);
}
