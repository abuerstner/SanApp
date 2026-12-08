using Microsoft.Extensions.Options;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Email;

namespace SanApp.Web.Configuration;

public sealed class BootstrapOptions
{
    public string AdminEmail { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;
}

public sealed class PublicIdentityOptions
{
    public string PublicBaseUrl { get; set; } = string.Empty;
}

public sealed class PasswordRecoveryOptions
{
    public string RateLimitKey { get; set; } = string.Empty;

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(1);
}

public sealed class InvitationOptions
{
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(72);
}

public sealed class DatabaseOptions
{
    public string ApplicationConnectionString { get; set; } = string.Empty;

    public string MigrationGateConnectionString { get; set; } = string.Empty;
}

public static class OptionsValidation
{
    public static IServiceCollection AddValidatedApplicationOptions(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<BootstrapOptions>()
            .Bind(configuration.GetSection("Bootstrap"))
            .Validate(options => EmailAddress.TryCreate(options.AdminEmail, out _),
                "Bootstrap:AdminEmail must be a valid email address.")
            .Validate(options => IsPasswordPolicyCompliant(options.AdminPassword),
                "Bootstrap:AdminPassword must meet the configured Identity password policy.")
            .ValidateOnStart();

        services.AddOptions<PublicIdentityOptions>()
            .Bind(configuration.GetSection("Identity"))
            .Validate(options => Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps,
                "Identity:PublicBaseUrl must be an absolute HTTPS URL.")
            .ValidateOnStart();

        services.AddOptions<PasswordRecoveryOptions>()
            .Bind(configuration.GetSection("Identity:PasswordRecovery"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.RateLimitKey),
                "Identity:PasswordRecovery:RateLimitKey must be configured.")
            .Validate(options => options.Lifetime > TimeSpan.Zero,
                "Identity:PasswordRecovery:Lifetime must be greater than zero.")
            .ValidateOnStart();

        services.AddOptions<InvitationOptions>()
            .Bind(configuration.GetSection("Identity:Invitation"))
            .Validate(options => options.Lifetime > TimeSpan.Zero,
                "Identity:Invitation:Lifetime must be greater than zero.")
            .ValidateOnStart();

        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Host),
                "Email:Smtp:Host must be configured.")
            .Validate(options => options.Port is > 0 and <= 65535,
                "Email:Smtp:Port must be between 1 and 65535.")
            .Validate(options => EmailAddress.TryCreate(options.From, out _),
                "Email:Smtp:From must be a valid email address.")
            .Validate(options => string.IsNullOrWhiteSpace(options.UserName)
                == string.IsNullOrWhiteSpace(options.Password),
                "Email:Smtp:UserName and Email:Smtp:Password must be configured together.")
            .ValidateOnStart();

        services.AddOptions<DatabaseOptions>()
            .Configure(options =>
            {
                options.ApplicationConnectionString = configuration.GetConnectionString("sanapp") ?? string.Empty;
                options.MigrationGateConnectionString = configuration.GetConnectionString("sanapp-migration-gate") ?? string.Empty;
            })
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApplicationConnectionString),
                "ConnectionStrings:sanapp must be configured.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.MigrationGateConnectionString),
                "ConnectionStrings:sanapp-migration-gate must be configured.")
            .ValidateOnStart();

        return services;
    }

    private static bool IsPasswordPolicyCompliant(string password) =>
        password.Length >= 12
        && password.Any(char.IsUpper)
        && password.Any(char.IsLower)
        && password.Any(char.IsDigit)
        && password.Any(character => !char.IsLetterOrDigit(character));
}
