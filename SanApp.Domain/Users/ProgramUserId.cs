namespace SanApp.Domain.Users;

public readonly record struct ProgramUserId
{
    public Guid Value { get; }

    public ProgramUserId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static ProgramUserId New() => new(Guid.NewGuid());
}
