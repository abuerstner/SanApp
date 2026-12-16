using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleTypesSpecification : Specification<VehicleType>
{
    public VehicleTypesSpecification(bool includeInactive)
    {
        if (!includeInactive)
        {
            ApplyCriteria(vehicleType => vehicleType.IsActive);
        }

        ApplyOrderBy(vehicleTypes => vehicleTypes.OrderBy(vehicleType => vehicleType.NormalizedName));
    }
}