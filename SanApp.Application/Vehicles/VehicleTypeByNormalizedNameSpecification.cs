using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleTypeByNormalizedNameSpecification : Specification<VehicleType>
{
    public VehicleTypeByNormalizedNameSpecification(string normalizedName, VehicleTypeId? excludingId = null)
    {
        if (excludingId is { } vehicleTypeId)
        {
            ApplyCriteria(vehicleType => vehicleType.NormalizedName == normalizedName && vehicleType.Id != vehicleTypeId);
        }
        else
        {
            ApplyCriteria(vehicleType => vehicleType.NormalizedName == normalizedName);
        }
    }
}