using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class GetProgramUserDetailsQueryHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers)
    : IQueryHandler<GetProgramUserDetailsQuery, OperationResult<ProgramUserDetailsResult>>
{
    public async Task<OperationResult<ProgramUserDetailsResult>> Handle(
        GetProgramUserDetailsQuery query,
        CancellationToken cancellationToken)
    {
        var authorizationResult = await currentUserAuthorization
            .EnsurePermissionAsync(PermissionCatalog.UsersView, cancellationToken)
            .ConfigureAwait(false);
        if (!authorizationResult.IsSuccess)
        {
            return OperationResult<ProgramUserDetailsResult>.Failure(authorizationResult.Errors.ToArray());
        }

        var user = await programUsers.FirstOrDefaultAsync(
            new ProgramUserByIdSpecification(new ProgramUserId(query.Id)),
            cancellationToken).ConfigureAwait(false);
        return user is null
            ? OperationResult<ProgramUserDetailsResult>.Failure(new ResultError(
                "Users.NotFound",
                "Der Benutzer wurde nicht gefunden.",
                ResultErrorType.NotFound))
            : OperationResult<ProgramUserDetailsResult>.Success(ProgramUserDetailsResult.From(user));
    }
}
