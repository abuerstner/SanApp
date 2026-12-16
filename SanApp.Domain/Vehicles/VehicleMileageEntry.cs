namespace SanApp.Domain.Vehicles;

public sealed class VehicleMileageEntry
{
    private VehicleMileageEntry()
    {
    }

    internal VehicleMileageEntry(Guid id, VehicleId vehicleId, DateOnly recordedDate, int mileage)
    {
        Id = id;
        VehicleId = vehicleId;
        RecordedDate = recordedDate;
        Mileage = mileage;
    }

    public Guid Id { get; private set; }

    public VehicleId VehicleId { get; private set; }

    public DateOnly RecordedDate { get; private set; }

    public int Mileage { get; private set; }
}