namespace SanApp.Application.Common.Email;

public sealed record EmailMessage(
    string Recipient,
    string Subject,
    string TextBody,
    string? HtmlBody = null);
