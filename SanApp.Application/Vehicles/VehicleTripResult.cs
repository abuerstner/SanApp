using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleTripResult(
    Guid Id,
    DateTime StartedAt,
    DateTime EndedAt,
    int StartMileage,
    int EndMileage,
    string Driver,
    string Reason)
{
    public int Distance => EndMileage - StartMileage;

    public static VehicleTripResult From(VehicleTripRecord record) => new(
        record.Id,
        record.StartedAt,
        record.EndedAt,
        record.StartMileage,
        record.EndMileage,
        record.Driver,
        record.Reason);
}