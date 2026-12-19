using SanApp.Application.MedicalDevices;

namespace SanApp.Application.Vehicles;

public sealed record VehicleDetailResult(
    VehicleResult Vehicle,
    IReadOnlyList<VehicleMaintenanceResult> MaintenanceRecords,
    IReadOnlyList<VehicleMileageResult> MileageReadings,
    IReadOnlyList<VehicleTripResult> TripRecords,
    IReadOnlyList<MedicalDeviceResult> MedicalDevices);