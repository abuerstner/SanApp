using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleMileageResult(Guid Id, DateOnly RecordedDate, int Mileage)
{
    public static VehicleMileageResult From(VehicleMileageEntry reading) =>
        new(reading.Id, reading.RecordedDate, reading.Mileage);
}