using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed record AdministratorAccessSnapshot(
    bool AdministratorRoleExists,
    int ActiveAdministratorCount,
    bool TargetIsActiveAdministrator);

public interface IAdministratorInvariantRepository
{
    Task AcquireMutationLockAsync(CancellationToken cancellationToken = default);

    Task<AdministratorAccessSnapshot> GetAccessSnapshotAsync(
        ProgramUserId targetProgramUserId,
        CancellationToken cancellationToken = default);
}

public sealed class AdministratorInvariant(
    AdministratorAccessPolicy accessPolicy,
    IAdministratorInvariantRepository repository,
    IUnitOfWork unitOfWork)
{
    public Task<OperationResult> ExecuteIfAdministratorAccessRemainsAsync(
        ProgramUserId targetProgramUserId,
        Func<CancellationToken, Task<OperationResult>> mutation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutation);

        return unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            await repository.AcquireMutationLockAsync(transactionToken).ConfigureAwait(false);
            var snapshot = await repository.GetAccessSnapshotAsync(targetProgramUserId, transactionToken)
                .ConfigureAwait(false);

            if (!snapshot.AdministratorRoleExists)
            {
                return OperationResult.Failure(new ResultError(
                    "Administrator.RoleUnavailable",
                    "Die Administratorrolle ist nicht verfügbar.",
                    ResultErrorType.Unavailable));
            }

            if (!accessPolicy.CanRemoveAdministratorAccess(
                    snapshot.ActiveAdministratorCount,
                    snapshot.TargetIsActiveAdministrator))
            {
                return OperationResult.Failure(new ResultError(
                    "Administrator.LastAccountRequired",
                    "Der letzte aktive Administrator muss erhalten bleiben.",
                    ResultErrorType.Conflict));
            }

            return await mutation(transactionToken).ConfigureAwait(false);
        }, cancellationToken);
    }
}
