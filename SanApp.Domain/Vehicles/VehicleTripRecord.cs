namespace SanApp.Domain.Vehicles;

public sealed class VehicleTripRecord
{
    private VehicleTripRecord()
    {
    }

    internal VehicleTripRecord(
        Guid id,
        VehicleId vehicleId,
        DateTime startedAt,
        DateTime endedAt,
        int startMileage,
        int endMileage,
        string driver,
        string reason)
    {
        Id = id;
        VehicleId = vehicleId;
        StartedAt = startedAt;
        EndedAt = endedAt;
        StartMileage = startMileage;
        EndMileage = endMileage;
        Driver = driver;
        Reason = reason;
    }

    public Guid Id { get; private set; }

    public VehicleId VehicleId { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime EndedAt { get; private set; }

    public int StartMileage { get; private set; }

    public int EndMileage { get; private set; }

    public string Driver { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;
}