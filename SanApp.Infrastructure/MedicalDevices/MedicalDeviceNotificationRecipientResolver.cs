using Microsoft.EntityFrameworkCore;
using SanApp.Application.Authorization;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.MedicalDevices;

internal static class MedicalDeviceNotificationRecipientResolver
{
    public static async Task<IReadOnlyList<ProgramUser>> GetActiveRecipientsAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var users = await dbContext.ProgramUsers
            .Where(user => user.Status == ProgramUserStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (users.Count == 0)
        {
            return [];
        }

        var userIds = users.Select(user => user.Id).ToHashSet();
        var assignments = (await dbContext.ProgramUserRoles.ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(assignment => userIds.Contains(assignment.ProgramUserId))
            .ToArray();
        var roles = await dbContext.ProgramRoles
            .Include(role => role.PermissionGrants)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var rolesById = roles.ToDictionary(role => role.Id);
        var assignmentsByUser = assignments.GroupBy(assignment => assignment.ProgramUserId)
            .ToDictionary(group => group.Key, group => group.ToArray());

        return users.Where(user =>
        {
            if (!assignmentsByUser.TryGetValue(user.Id, out var userAssignments))
            {
                return false;
            }

            var assignedRoles = userAssignments
                .Select(assignment => rolesById.GetValueOrDefault(assignment.RoleId))
                .Where(role => role is not null)
                .Select(role => role!)
                .ToArray();
            return HasNotificationPermission(assignedRoles);
        }).ToArray();
    }

    public static async Task<bool> HasActiveNotificationPermissionAsync(
        AppDbContext dbContext,
        ProgramUserId programUserId,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.ProgramUsers.SingleOrDefaultAsync(
                candidate => candidate.Id == programUserId && candidate.Status == ProgramUserStatus.Active,
                cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return false;
        }

        var assignments = await dbContext.ProgramUserRoles
            .Where(assignment => assignment.ProgramUserId == programUserId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (assignments.Count == 0)
        {
            return false;
        }

        var roleIds = assignments.Select(assignment => assignment.RoleId).ToHashSet();
        var roles = await dbContext.ProgramRoles
            .Include(role => role.PermissionGrants)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return HasNotificationPermission(roles.Where(role => roleIds.Contains(role.Id)));
    }

    private static bool HasNotificationPermission(IEnumerable<Role> assignedRoles)
    {
        var roles = assignedRoles.ToArray();
        return roles.Any(role => role.IsSystemProtected)
            || EffectivePermissionCalculator.Calculate(roles).Contains(PermissionCatalog.MedicalDevicesNotifications);
    }
}