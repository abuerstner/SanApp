using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleMaintenanceResult(
    Guid Id,
    VehicleMaintenanceType Type,
    DateOnly PerformedDate,
    string Workshop,
    int MileageAtRecord,
    string OutcomeAndNotes,
    DateOnly? NextDueDate)
{
    public static VehicleMaintenanceResult From(VehicleMaintenanceRecord record) => new(
        record.Id,
        record.Type,
        record.PerformedDate,
        record.Workshop,
        record.MileageAtRecord,
        record.OutcomeAndNotes,
        record.NextDueDate);
}