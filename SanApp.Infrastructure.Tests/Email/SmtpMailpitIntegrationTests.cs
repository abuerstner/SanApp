using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SanApp.Application.Common.Email;
using SanApp.Infrastructure.Email;

namespace SanApp.Infrastructure.Tests.Email;

public sealed class SmtpMailpitIntegrationTests
{
    [Fact]
    public async Task Smtp_sender_delivers_unique_test_message_to_mailpit()
    {
        var host = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_SMTP_HOST");
        var portValue = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_SMTP_PORT");
        var from = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_FROM");
        var apiUrl = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_API_URL");
        var port = 0;
        if (string.IsNullOrWhiteSpace(host)
            || !int.TryParse(portValue, out port)
            || string.IsNullOrWhiteSpace(from)
            || string.IsNullOrWhiteSpace(apiUrl))
        {
            Assert.Skip("Set the SANAPP_TEST_MAILPIT_* variables to run the opt-in Mailpit delivery test.");
            return;
        }

        var sender = new SmtpEmailSender(
            Options.Create(new SmtpOptions
            {
                Host = host,
                Port = port,
                From = from,
                SenderName = "SanApp Integrationstest",
                UserName = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_USERNAME") ?? string.Empty,
                Password = Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_PASSWORD") ?? string.Empty,
                EnableSsl = bool.TryParse(
                    Environment.GetEnvironmentVariable("SANAPP_TEST_MAILPIT_ENABLE_SSL"), out var enableSsl)
                    && enableSsl
            }),
            NullLogger<SmtpEmailSender>.Instance);

        var token = Guid.NewGuid().ToString("N");
        var recipient = $"mailpit-probe-{token}@example.invalid";
        var subject = $"SanApp Mailpit-Abnahmetest {token}";
        var result = await sender.SendAsync(new EmailMessage(
            recipient,
            subject,
            "Automatischer SMTP-Abnahmetest. Diese Nachricht enthält keine personenbezogenen Daten."),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors.Select(error => error.Message)));

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var apiUri = new Uri(new Uri(apiUrl.TrimEnd('/') + "/"), "api/v1/messages?start=0&limit=100");
        var deadline = DateTimeOffset.UtcNow.AddSeconds(20);
        var found = false;
        do
        {
            using var response = await client.GetAsync(apiUri, TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
            found = document.RootElement
                .GetProperty("messages")
                .EnumerateArray()
                .Any(message =>
                {
                    var messageJson = message.GetRawText();
                    return messageJson.Contains(subject, StringComparison.Ordinal)
                        && messageJson.Contains(recipient, StringComparison.OrdinalIgnoreCase);
                });

            if (!found)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken);
            }
        } while (!found && DateTimeOffset.UtcNow < deadline);

        Assert.True(found, "Die eindeutige Testnachricht wurde in Mailpit nicht gefunden.");
    }
}