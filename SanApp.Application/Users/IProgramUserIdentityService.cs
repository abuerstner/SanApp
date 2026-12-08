using SanApp.Application.Common.Results;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public interface IProgramUserIdentityService
{
    Task<OperationResult<Guid>> CreatePendingUserAsync(
        ProgramUserId programUserId,
        EmailAddress email,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetAccountLockedAsync(
        Guid identityUserId,
        bool isLocked,
        CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteUserAsync(
        Guid identityUserId,
        CancellationToken cancellationToken = default);
}
