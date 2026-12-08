using Microsoft.AspNetCore.Authorization;
using SanApp.Application.Identity;

namespace SanApp.Web.Authorization;

public sealed class BootstrapPasswordChangeRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "BootstrapPasswordChange";
}
