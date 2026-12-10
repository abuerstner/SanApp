using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Identity;

public sealed class IdentitySeeder(
    UserManager<SanAppIdentityUser> userManager,
    AppDbContext dbContext,
    IUnitOfWork unitOfWork,
    SanApp.Application.Users.IAdministratorInvariantRepository administratorRepository,
    IConfiguration configuration)
{
    public Task<OperationResult> SeedAsync(CancellationToken cancellationToken = default) =>
        unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            await administratorRepository.AcquireMutationLockAsync(transactionToken).ConfigureAwait(false);

            var configuredEmail = configuration["Bootstrap:AdminEmail"];
            var bootstrapPassword = configuration["Bootstrap:AdminPassword"];
            if (!EmailAddress.TryCreate(configuredEmail, out var email) || email is null
                || string.IsNullOrWhiteSpace(bootstrapPassword))
            {
                return OperationResult.Failure(new ResultError(
                    "Bootstrap.ConfigurationInvalid",
                    "Die Bootstrap-Konfiguration ist ungültig.",
                    ResultErrorType.Validation));
            }

            var identityUser = await userManager.FindByEmailAsync(email.Value).ConfigureAwait(false);
            ProgramUser? programUser;
            if (identityUser is null)
            {
                var programUserId = ProgramUserId.New();
                identityUser = new SanAppIdentityUser
                {
                    Id = Guid.NewGuid(),
                    ProgramUserId = programUserId.Value,
                    UserName = email.Value,
                    Email = email.Value,
                    EmailConfirmed = true,
                    MustChangeBootstrapPassword = true
                };
                var createResult = await userManager.CreateAsync(identityUser, bootstrapPassword).ConfigureAwait(false);
                if (!createResult.Succeeded)
                {
                    return BootstrapIdentityCreationFailure();
                }

                if (!ProgramUser.TryCreateBootstrapAdministrator(
                        programUserId,
                        email,
                        "Initial",
                        "Administrator",
                        identityUser.Id,
                        DateTimeOffset.UtcNow,
                        out programUser)
                    || programUser is null)
                {
                    return BootstrapIdentityCreationFailure();
                }

                await dbContext.ProgramUsers.AddAsync(programUser, transactionToken).ConfigureAwait(false);
            }
            else
            {
                if (!identityUser.EmailConfirmed || !identityUser.LockoutEnabled)
                {
                    identityUser.EmailConfirmed = true;
                    identityUser.LockoutEnabled = true;
                    var updateResult = await userManager.UpdateAsync(identityUser).ConfigureAwait(false);
                    if (!updateResult.Succeeded)
                    {
                        return BootstrapIdentityCreationFailure();
                    }
                }

                programUser = await dbContext.ProgramUsers
                    .SingleOrDefaultAsync(user => user.IdentityUserId == identityUser.Id, transactionToken)
                    .ConfigureAwait(false);
                if (programUser is null)
                {
                    var programUserId = identityUser.ProgramUserId == Guid.Empty
                        ? ProgramUserId.New()
                        : new ProgramUserId(identityUser.ProgramUserId);
                    identityUser.ProgramUserId = programUserId.Value;
                    var updateResult = await userManager.UpdateAsync(identityUser).ConfigureAwait(false);
                    if (!updateResult.Succeeded
                        || !ProgramUser.TryCreateBootstrapAdministrator(
                            programUserId,
                            email,
                            "Initial",
                            "Administrator",
                            identityUser.Id,
                            DateTimeOffset.UtcNow,
                            out programUser)
                        || programUser is null)
                    {
                        return BootstrapIdentityCreationFailure();
                    }

                    await dbContext.ProgramUsers.AddAsync(programUser, transactionToken).ConfigureAwait(false);
                }
            }

            if (programUser.Status != ProgramUserStatus.Active)
            {
                return OperationResult.Failure(new ResultError(
                    "Bootstrap.AdministratorInactive",
                    "Das konfigurierte Administratorkonto ist nicht aktiv.",
                    ResultErrorType.Conflict));
            }

            var administratorRole = await dbContext.ProgramRoles
                .Include(role => role.PermissionGrants)
                .SingleOrDefaultAsync(
                    role => role.IsSystemProtected && role.NormalizedName == "ADMINISTRATOR",
                    transactionToken)
                .ConfigureAwait(false);
            if (administratorRole is null)
            {
                if (!Role.TryCreate(RoleId.New(), "Administrator", true, DateTimeOffset.UtcNow, out administratorRole)
                    || administratorRole is null)
                {
                    return BootstrapIdentityCreationFailure();
                }

                await dbContext.ProgramRoles.AddAsync(administratorRole, transactionToken).ConfigureAwait(false);
            }

            foreach (var definition in PermissionCatalog.All)
            {
                if (!PermissionKey.TryCreate(definition.Key, out var permissionKey) || permissionKey is null)
                {
                    return OperationResult.Failure(new ResultError(
                        "Bootstrap.PermissionCatalogInvalid",
                        "Der Berechtigungskatalog enthält einen ungültigen Eintrag.",
                        ResultErrorType.Unexpected));
                }

                var permissionExists = await dbContext.Permissions
                    .AnyAsync(permission => permission.Key == permissionKey, transactionToken)
                    .ConfigureAwait(false);
                if (!permissionExists)
                {
                    await dbContext.Permissions.AddAsync(
                        new Permission(PermissionId.New(), permissionKey, definition.DisplayNameDe, definition.DescriptionDe),
                        transactionToken).ConfigureAwait(false);
                }

                if (!administratorRole.PermissionGrants.Any(grant => grant.PermissionKey == permissionKey))
                {
                    administratorRole.GrantPermission(permissionKey, DateTimeOffset.UtcNow);
                }
            }

            var administratorAssignmentExists = await dbContext.ProgramUserRoles
                .AnyAsync(
                    assignment => assignment.ProgramUserId == programUser.Id && assignment.RoleId == administratorRole.Id,
                    transactionToken)
                .ConfigureAwait(false);
            if (!administratorAssignmentExists)
            {
                await dbContext.ProgramUserRoles.AddAsync(
                    new ProgramUserRole(programUser.Id, administratorRole.Id, DateTimeOffset.UtcNow, null),
                    transactionToken).ConfigureAwait(false);
            }

            return OperationResult.Success();
        }, cancellationToken);

    private static OperationResult BootstrapIdentityCreationFailure() =>
        OperationResult.Failure(new ResultError(
            "Bootstrap.AdministratorProvisioningFailed",
            "Das initiale Administratorkonto konnte nicht bereitgestellt werden.",
            ResultErrorType.Unavailable));
}
