using SanApp.Application.Common.Results;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Authorization;

public interface IPermissionCacheInvalidator
{
    Task<OperationResult> InvalidateProgramUserAsync(
        ProgramUserId programUserId,
        CancellationToken cancellationToken = default);

    Task<OperationResult> InvalidateRoleAsync(
        RoleId roleId,
        CancellationToken cancellationToken = default);
}
