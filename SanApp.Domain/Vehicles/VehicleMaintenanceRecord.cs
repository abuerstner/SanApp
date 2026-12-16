namespace SanApp.Domain.Vehicles;

public sealed class VehicleMaintenanceRecord
{
    private VehicleMaintenanceRecord()
    {
    }

    internal VehicleMaintenanceRecord(
        Guid id,
        VehicleId vehicleId,
        VehicleMaintenanceType type,
        DateOnly performedDate,
        string workshop,
        int mileageAtRecord,
        string outcomeAndNotes,
        DateOnly? nextDueDate)
    {
        Id = id;
        VehicleId = vehicleId;
        Type = type;
        PerformedDate = performedDate;
        Workshop = workshop;
        MileageAtRecord = mileageAtRecord;
        OutcomeAndNotes = outcomeAndNotes;
        NextDueDate = nextDueDate;
    }

    public Guid Id { get; private set; }

    public VehicleId VehicleId { get; private set; }

    public VehicleMaintenanceType Type { get; private set; }

    public DateOnly PerformedDate { get; private set; }

    public string Workshop { get; private set; } = string.Empty;

    public int MileageAtRecord { get; private set; }

    public string OutcomeAndNotes { get; private set; } = string.Empty;

    public DateOnly? NextDueDate { get; private set; }
}