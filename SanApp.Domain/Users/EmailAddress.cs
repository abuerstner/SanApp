using System.Net.Mail;

namespace SanApp.Domain.Users;

public sealed record EmailAddress
{
    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static EmailAddress FromStoredValue(string value)
    {
        if (!TryCreate(value, out var emailAddress) || emailAddress is null)
        {
            throw new InvalidOperationException("The persisted email address is invalid.");
        }

        return emailAddress;
    }

    public static bool TryCreate(string? value, out EmailAddress? emailAddress)
    {
        emailAddress = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim();
        try
        {
            var parsed = new MailAddress(candidate);
            if (!string.Equals(parsed.Address, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            emailAddress = new EmailAddress(parsed.Address.ToLowerInvariant());
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public override string ToString() => Value;
}
