using Microsoft.AspNetCore.Identity;

namespace SanApp.Infrastructure.Identity;

public sealed class SanAppIdentityUser : IdentityUser<Guid>
{
    public Guid ProgramUserId { get; set; }

    public bool MustChangeBootstrapPassword { get; set; }
}
