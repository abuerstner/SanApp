using SanApp.Domain.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users.Specifications;

public sealed class ProgramUserByIdWithInvitationsSpecification : Specification<ProgramUser>
{
    public ProgramUserByIdWithInvitationsSpecification(ProgramUserId id)
    {
        ApplyCriteria(user => user.Id == id);
        AddInclude(user => user.Invitations);
    }
}
