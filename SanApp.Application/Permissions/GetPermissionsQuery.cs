using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Permissions;

public sealed record GetPermissionsQuery : IQuery<OperationResult<PermissionListResult>>;

public sealed record PermissionListResult(IReadOnlyList<PermissionDefinition> Permissions);
