using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleTypeResult(Guid Id, string Name, bool IsActive)
{
    public static VehicleTypeResult From(VehicleType vehicleType) =>
        new(vehicleType.Id.Value, vehicleType.Name, vehicleType.IsActive);
}