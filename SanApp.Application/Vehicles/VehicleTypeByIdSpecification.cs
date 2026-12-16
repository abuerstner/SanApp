using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleTypeByIdSpecification : Specification<VehicleType>
{
    public VehicleTypeByIdSpecification(VehicleTypeId id) => ApplyCriteria(vehicleType => vehicleType.Id == id);
}