namespace SanApp.Domain.MedicalDevices;

public readonly record struct MedicalDeviceCategoryId
{
    public Guid Value { get; }

    public MedicalDeviceCategoryId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static MedicalDeviceCategoryId New() => new(Guid.NewGuid());
}