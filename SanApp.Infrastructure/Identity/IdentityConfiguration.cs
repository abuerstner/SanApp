using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SanApp.Infrastructure.Identity;

public static class IdentityConfiguration
{
    public static IServiceCollection AddIdentityConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<IdentityOptions>(options =>
        {
            options.Password.RequiredLength = 12;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireDigit = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequiredUniqueChars = 1;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.SignIn.RequireConfirmedEmail = true;
            options.User.RequireUniqueEmail = true;
        });

        var resetLifetime = configuration.GetValue<TimeSpan?>("Identity:PasswordRecovery:Lifetime")
            ?? TimeSpan.FromHours(1);
        var invitationLifetime = configuration.GetValue<TimeSpan?>("Identity:Invitation:Lifetime")
            ?? TimeSpan.FromHours(72);
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = resetLifetime);
        services.Configure<InvitationTokenProviderOptions>(options =>
        {
            options.Name = InvitationTokenProvider.ProviderName;
            options.TokenLifespan = invitationLifetime;
        });
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(2));

        return services;
    }
}
