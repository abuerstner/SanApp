using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleSettingsByIdSpecification : Specification<VehicleSettings>
{
    public VehicleSettingsByIdSpecification(int id) => ApplyCriteria(settings => settings.Id == id);
}