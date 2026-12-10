using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SanApp.Web.Configuration;
using Xunit;

namespace SanApp.Web.Tests.Configuration;

public sealed class OptionsValidationTests
{
    [Fact]
    public void AddValidatedApplicationOptions_uses_configured_lifetimes_and_accepts_https()
    {
        var services = new ServiceCollection();
        services.AddValidatedApplicationOptions(CreateConfiguration("https://example.org"));
        using var provider = services.BuildServiceProvider();

        Assert.Equal(TimeSpan.FromHours(72), provider.GetRequiredService<IOptions<InvitationOptions>>().Value.Lifetime);
        Assert.Equal(TimeSpan.FromHours(1), provider.GetRequiredService<IOptions<PasswordRecoveryOptions>>().Value.Lifetime);
        Assert.Equal("https://example.org", provider.GetRequiredService<IOptions<PublicIdentityOptions>>().Value.PublicBaseUrl);
    }

    [Fact]
    public void AddValidatedApplicationOptions_rejects_non_https_public_base_url()
    {
        var services = new ServiceCollection();
        services.AddValidatedApplicationOptions(CreateConfiguration("http://example.org"));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<PublicIdentityOptions>>().Value);
    }

    [Fact]
    public void AddValidatedApplicationOptions_rejects_weak_bootstrap_password()
    {
        var services = new ServiceCollection();
        services.AddValidatedApplicationOptions(CreateConfiguration("https://example.org", "short"));
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<BootstrapOptions>>().Value);
    }

    private static IConfiguration CreateConfiguration(string publicBaseUrl, string adminPassword = "NotARealSecret123!") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bootstrap:AdminEmail"] = "admin@example.org",
            ["Bootstrap:AdminPassword"] = adminPassword,
            ["Identity:PublicBaseUrl"] = publicBaseUrl,
            ["Identity:PasswordRecovery:RateLimitKey"] = "development-only-test-key",
            ["Email:Smtp:Host"] = "smtp.example.org",
            ["Email:Smtp:Port"] = "587",
            ["Email:Smtp:From"] = "noreply@example.org",
            ["ConnectionStrings:sanapp"] = "Host=localhost;Database=sanapp",
            ["ConnectionStrings:sanapp-migration-gate"] = "Host=localhost;Database=sanapp_gate"
        })
        .Build();
}
