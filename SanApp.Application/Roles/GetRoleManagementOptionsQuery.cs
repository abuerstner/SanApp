using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record GetRoleManagementOptionsQuery : IQuery<OperationResult<RoleManagementOptionsResult>>;

public sealed record ProgramUserRoleOptionResult(Guid Id, string Email, string FullName);

public sealed record ProgramUserRoleAssignmentResult(Guid ProgramUserId, Guid RoleId);

public sealed record RoleManagementOptionsResult(
    IReadOnlyList<RoleDetailsResult> Roles,
    IReadOnlyList<ProgramUserRoleOptionResult> Users,
    IReadOnlyList<ProgramUserRoleAssignmentResult> Assignments);
