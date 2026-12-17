using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record VehicleResult(
    Guid Id,
    string LicensePlate,
    string RadioCallSign,
    Guid VehicleTypeId,
    string VehicleType,
    string Manufacturer,
    string Model,
    int YearOfManufactureOrRegistration,
    int CurrentMileage,
    DateOnly NextTechnicalInspectionDueDate,
    DateOnly? NextMaintenanceDueDate,
    VehicleStatus Status,
    bool IsOperational,
    bool IsManuallyLocked,
    string? ManualLockReason,
    bool IsDecommissioned,
    string? DecommissionReason)
{
    public string ImageUrl => HasCustomImage
        ? $"/vehicle-images/{Id:D}"
        : VehicleImagePath ?? string.Empty;

    public string? VehicleImagePath { get; init; }

    public bool HasCustomImage { get; init; }

    public static VehicleResult From(Vehicle vehicle) => new(
        vehicle.Id.Value,
        vehicle.LicensePlate,
        vehicle.RadioCallSign,
        vehicle.VehicleTypeId.Value,
        vehicle.VehicleType.Name,
        vehicle.Manufacturer,
        vehicle.Model,
        vehicle.YearOfManufactureOrRegistration,
        vehicle.CurrentMileage,
        vehicle.NextTechnicalInspectionDueDate,
        vehicle.NextMaintenanceDueDate,
        vehicle.Status,
        vehicle.IsOperational,
        vehicle.IsManuallyLocked,
        vehicle.ManualLockReason,
        vehicle.IsDecommissioned,
        vehicle.DecommissionReason)
    {
        VehicleImagePath = vehicle.VehicleType.ImageData is not null
            ? $"/vehicle-type-images/{vehicle.VehicleTypeId.Value:D}"
            : vehicle.VehicleType.ImagePath,
        HasCustomImage = vehicle.ImageData is not null && vehicle.ImageContentType is not null
    };
}