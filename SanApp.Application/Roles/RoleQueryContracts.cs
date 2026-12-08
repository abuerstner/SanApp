using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record GetRolesQuery : IQuery<OperationResult<RoleListResult>>;

public sealed record GetRoleDetailsQuery(Guid RoleId) : IQuery<OperationResult<RoleDetailsResult>>;

public sealed record RoleListResult(IReadOnlyList<RoleDetailsResult> Roles);
