using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using SanApp.Application.Common.Email;
using SystemAuthenticationException = System.Security.Authentication.AuthenticationException;
using MailKitAuthenticationException = MailKit.Security.AuthenticationException;
using SanApp.Application.Common.Results;
using SanApp.Domain.Users;

namespace SanApp.Infrastructure.Email;

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;

    public async Task<OperationResult> SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!EmailAddress.TryCreate(message.Recipient, out var recipient) || recipient is null)
        {
            return OperationResult.Failure(new ResultError(
                "Email.InvalidRecipient",
                "Die Empfängeradresse ist ungültig.",
                ResultErrorType.Validation));
        }

        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(_options.SenderName, _options.From));
        email.To.Add(new MailboxAddress(string.Empty, recipient.Value));
        email.Subject = message.Subject;
        email.Body = new BodyBuilder
        {
            TextBody = message.TextBody,
            HtmlBody = message.HtmlBody
        }.ToMessageBody();

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(
                _options.Host,
                _options.Port,
                _options.EnableSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.Auto,
                cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(_options.UserName)
                && !string.IsNullOrWhiteSpace(_options.Password))
            {
                await client.AuthenticateAsync(
                    _options.UserName,
                    _options.Password,
                    cancellationToken).ConfigureAwait(false);
            }
            await client.SendAsync(new SendRequest(email), cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
            return OperationResult.Success();
        }
        catch (SslHandshakeException exception)
        {
            logger.LogError(exception, "SMTP SSL/TLS handshake failed during email delivery.");
        }
        catch (SystemAuthenticationException exception)
        {
            logger.LogError(exception, "SMTP authentication transport failed during email delivery.");
        }
        catch (MailKitAuthenticationException exception)
        {
            logger.LogError(exception, "SMTP authentication failed during email delivery.");
        }
        catch (SmtpCommandException)
        {
            logger.LogError("SMTP rejected an email delivery request.");
        }
        catch (SmtpProtocolException)
        {
            logger.LogError("SMTP protocol communication failed during email delivery.");
        }
        catch (SocketException)
        {
            logger.LogError("SMTP transport is unavailable for email delivery.");
        }

        return OperationResult.Failure(new ResultError(
            "Email.DeliveryFailed",
            "Die E-Mail konnte nicht zugestellt werden.",
            ResultErrorType.Unavailable));
    }
}
