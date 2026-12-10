using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Identity;

namespace SanApp.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<SanAppIdentityUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<ProgramUser> ProgramUsers => Set<ProgramUser>();

    public DbSet<UserInvitation> UserInvitations => Set<UserInvitation>();

    public DbSet<Role> ProgramRoles => Set<Role>();

    public DbSet<RolePermissionGrant> RolePermissionGrants => Set<RolePermissionGrant>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<ProgramUserRole> ProgramUserRoles => Set<ProgramUserRole>();

    public DbSet<PasswordResetRateLimitHit> PasswordResetRateLimitHits => Set<PasswordResetRateLimitHit>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
