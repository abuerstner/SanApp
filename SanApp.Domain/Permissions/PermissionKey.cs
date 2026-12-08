namespace SanApp.Domain.Permissions;

public sealed record PermissionKey
{
    private PermissionKey(string value) => Value = value;

    public string Value { get; }

    public static PermissionKey FromStoredValue(string value)
    {
        if (!TryCreate(value, out var permissionKey) || permissionKey is null)
        {
            throw new InvalidOperationException("The persisted permission key is invalid.");
        }

        return permissionKey;
    }

    public static bool TryCreate(string? value, out PermissionKey? permissionKey)
    {
        permissionKey = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var segments = value.Split('.');
        if (segments.Length < 2 || segments.Any(segment =>
                segment.Length == 0
                || !char.IsAsciiLetter(segment[0])
                || segment.Any(character => !char.IsAsciiLetterOrDigit(character))))
        {
            return false;
        }

        permissionKey = new PermissionKey(value);
        return true;
    }

    public override string ToString() => Value;
}
