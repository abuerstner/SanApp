using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Authorization;

public sealed class ProgramUserByIdentityIdSpecification : Specification<ProgramUser>
{
    public ProgramUserByIdentityIdSpecification(Guid identityUserId) =>
        ApplyCriteria(user => user.IdentityUserId == identityUserId);
}
