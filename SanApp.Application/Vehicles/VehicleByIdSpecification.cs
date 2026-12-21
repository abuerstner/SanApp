using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleByIdSpecification : Specification<Vehicle>
{
    public VehicleByIdSpecification(VehicleId id, bool includeType = false)
    {
        ApplyCriteria(vehicle => vehicle.Id == id);
        AddInclude(vehicle => vehicle.TripRecords);
        if (includeType)
        {
            AddInclude(vehicle => vehicle.VehicleType);
        }
    }
}