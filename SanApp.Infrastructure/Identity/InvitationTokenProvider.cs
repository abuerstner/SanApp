using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SanApp.Infrastructure.Identity;

public sealed class InvitationTokenProviderOptions : DataProtectionTokenProviderOptions;

public sealed class InvitationTokenProvider : DataProtectorTokenProvider<SanAppIdentityUser>
{
    public const string ProviderName = "SanApp.Invitation";

    public InvitationTokenProvider(
        IDataProtectionProvider dataProtectionProvider,
        IOptions<InvitationTokenProviderOptions> options,
        ILogger<DataProtectorTokenProvider<SanAppIdentityUser>> logger)
        : base(dataProtectionProvider, options, logger)
    {
    }
}
