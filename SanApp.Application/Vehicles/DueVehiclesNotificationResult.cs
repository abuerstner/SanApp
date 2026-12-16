using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record DueVehicleNotificationResult(
    Guid Id,
    string LicensePlate,
    string RadioCallSign,
    VehicleStatus Status,
    DateOnly NextTechnicalInspectionDueDate,
    DateOnly? NextMaintenanceDueDate,
    bool IsOverdue);

public sealed record DueVehiclesNotificationResult(IReadOnlyList<DueVehicleNotificationResult> Vehicles)
{
    public int DueSoonCount => Vehicles.Count(vehicle => !vehicle.IsOverdue);

    public int OverdueCount => Vehicles.Count(vehicle => vehicle.IsOverdue);
}