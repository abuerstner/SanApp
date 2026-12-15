namespace SanApp.Domain.MedicalDevices;

public readonly record struct MedicalDeviceId
{
    public Guid Value { get; }

    public MedicalDeviceId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static MedicalDeviceId New() => new(Guid.NewGuid());
}