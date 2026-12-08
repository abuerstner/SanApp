using Microsoft.EntityFrameworkCore;
using SanApp.Application.Users;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Persistence.Repositories;

public sealed class AdministratorInvariantRepository(AppDbContext dbContext) : IAdministratorInvariantRepository
{
    private const int AdministratorMutationLockKey = 1_371_019_941;

    public async Task AcquireMutationLockAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({AdministratorMutationLockKey})",
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<AdministratorAccessSnapshot> GetAccessSnapshotAsync(
        ProgramUserId targetProgramUserId,
        CancellationToken cancellationToken = default)
    {
        var administratorRoleId = await dbContext.ProgramRoles
            .Where(role => role.IsSystemProtected && role.NormalizedName == "ADMINISTRATOR")
            .Select(role => (SanApp.Domain.Roles.RoleId?)role.Id)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (administratorRoleId is null)
        {
            return new AdministratorAccessSnapshot(false, 0, false);
        }

        var activeAdministratorIds = await (
                from assignment in dbContext.ProgramUserRoles
                join user in dbContext.ProgramUsers on assignment.ProgramUserId equals user.Id
                where assignment.RoleId == administratorRoleId.Value
                    && user.Status == ProgramUserStatus.Active
                select assignment.ProgramUserId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AdministratorAccessSnapshot(
            true,
            activeAdministratorIds.Count,
            activeAdministratorIds.Contains(targetProgramUserId));
    }
}
