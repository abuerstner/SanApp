namespace SanApp.Domain.Vehicles;

public readonly record struct VehicleId
{
    public Guid Value { get; }

    public VehicleId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static VehicleId New() => new(Guid.NewGuid());
}