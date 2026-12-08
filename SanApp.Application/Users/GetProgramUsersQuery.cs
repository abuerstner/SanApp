using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed record GetProgramUsersQuery(
    int PageNumber = 1,
    int PageSize = 50,
    ProgramUserStatus? Status = null) : IQuery<OperationResult<ProgramUserListResult>>;

public sealed record ProgramUserListResult(
    IReadOnlyList<ProgramUserDetailsResult> Users,
    int PageNumber,
    int PageSize);
