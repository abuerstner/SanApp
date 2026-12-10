using Microsoft.AspNetCore.Authorization;

namespace SanApp.Web.Authorization;

public sealed record PermissionRequirement(string PermissionKey) : IAuthorizationRequirement;
