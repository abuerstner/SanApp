using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleTypeResult(Guid Id, string Name, bool IsActive, string? ImagePath = null)
{
    public static VehicleTypeResult From(VehicleType vehicleType) =>
        new(
            vehicleType.Id.Value,
            vehicleType.Name,
            vehicleType.IsActive,
            vehicleType.ImageData is not null
                ? $"/vehicle-type-images/{vehicleType.Id.Value:D}"
                : vehicleType.ImagePath);
}