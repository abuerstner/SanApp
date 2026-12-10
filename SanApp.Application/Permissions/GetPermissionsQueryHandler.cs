using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Permissions;

public sealed class GetPermissionsQueryHandler(ICurrentUserAuthorization authorization)
    : IQueryHandler<GetPermissionsQuery, OperationResult<PermissionListResult>>
{
    public async Task<OperationResult<PermissionListResult>> Handle(
        GetPermissionsQuery query,
        CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.PermissionsView, cancellationToken)
            .ConfigureAwait(false);
        return permission.IsSuccess
            ? OperationResult<PermissionListResult>.Success(new PermissionListResult(PermissionCatalog.All))
            : OperationResult<PermissionListResult>.Failure(permission.Errors.ToArray());
    }
}
