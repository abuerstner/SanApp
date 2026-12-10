using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Permissions;

public sealed record GetCurrentUserPermissionsQuery : IQuery<OperationResult<IReadOnlySet<string>>>;
