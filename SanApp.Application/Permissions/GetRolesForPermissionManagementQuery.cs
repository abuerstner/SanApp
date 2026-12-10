using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;
using SanApp.Application.Roles;

namespace SanApp.Application.Permissions;

public sealed record GetRolesForPermissionManagementQuery : IQuery<OperationResult<RoleListResult>>;
