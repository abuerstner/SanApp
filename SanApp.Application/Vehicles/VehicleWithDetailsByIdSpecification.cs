using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleWithDetailsByIdSpecification : Specification<Vehicle>
{
    public VehicleWithDetailsByIdSpecification(VehicleId id)
    {
        ApplyCriteria(vehicle => vehicle.Id == id);
        AddInclude(vehicle => vehicle.VehicleType);
        AddInclude(vehicle => vehicle.MaintenanceRecords);
        AddInclude(vehicle => vehicle.MileageReadings);
        AddInclude(vehicle => vehicle.TripRecords);
    }
}