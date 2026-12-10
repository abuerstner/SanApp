namespace SanApp.Domain.Roles;

public readonly record struct RoleId
{
    public Guid Value { get; }

    public RoleId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static RoleId New() => new(Guid.NewGuid());
}
