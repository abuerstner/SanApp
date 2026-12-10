using SanApp.Application.Common.Results;

namespace SanApp.Application.Common.Email;

public interface IEmailSender
{
    Task<OperationResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
