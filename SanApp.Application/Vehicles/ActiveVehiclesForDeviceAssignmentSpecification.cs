using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class ActiveVehiclesForDeviceAssignmentSpecification : Specification<Vehicle>
{
    public ActiveVehiclesForDeviceAssignmentSpecification()
    {
        ApplyCriteria(vehicle => !vehicle.IsDecommissioned);
        ApplyOrderBy(vehicles => vehicles.OrderBy(vehicle => vehicle.NormalizedLicensePlate));
    }
}