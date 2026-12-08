using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users.Specifications;

public sealed class ProgramUserByIdentityIdWithInvitationsSpecification : Specification<ProgramUser>
{
    public ProgramUserByIdentityIdWithInvitationsSpecification(Guid identityUserId)
    {
        ApplyCriteria(user => user.IdentityUserId == identityUserId);
        AddInclude(user => user.Invitations);
    }
}
