namespace SanApp.Domain.Vehicles;

public readonly record struct VehicleTypeId
{
    public Guid Value { get; }

    public VehicleTypeId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An identifier cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static VehicleTypeId New() => new(Guid.NewGuid());
}