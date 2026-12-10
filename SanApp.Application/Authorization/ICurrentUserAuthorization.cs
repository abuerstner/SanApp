using SanApp.Application.Common.Results;
using SanApp.Domain.Users;

namespace SanApp.Application.Authorization;

public interface ICurrentUserAuthorization
{
    Task<OperationResult<ProgramUser>> GetActiveProgramUserAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> EnsurePermissionAsync(string permissionKey, CancellationToken cancellationToken = default);
}
