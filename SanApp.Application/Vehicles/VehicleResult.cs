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
        vehicle.DecommissionReason);
}