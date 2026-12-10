using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class GetProgramUsersQueryHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers)
    : IQueryHandler<GetProgramUsersQuery, OperationResult<ProgramUserListResult>>
{
    public async Task<OperationResult<ProgramUserListResult>> Handle(
        GetProgramUsersQuery query,
        CancellationToken cancellationToken)
    {
        var authorizationResult = await currentUserAuthorization
            .EnsurePermissionAsync(PermissionCatalog.UsersView, cancellationToken)
            .ConfigureAwait(false);
        if (!authorizationResult.IsSuccess)
        {
            return OperationResult<ProgramUserListResult>.Failure(authorizationResult.Errors.ToArray());
        }

        var users = await programUsers.ListAsync(
            new ProgramUsersSpecification(query.Status, query.PageNumber, query.PageSize),
            cancellationToken).ConfigureAwait(false);
        var result = new ProgramUserListResult(
            users.Select(ProgramUserDetailsResult.From).ToArray(),
            query.PageNumber,
            query.PageSize);
        return OperationResult<ProgramUserListResult>.Success(result);
    }
}
