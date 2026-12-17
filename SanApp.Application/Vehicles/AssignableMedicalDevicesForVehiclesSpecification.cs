using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Vehicles;

public sealed class AssignableMedicalDevicesForVehiclesSpecification : Specification<MedicalDevice>
{
    public AssignableMedicalDevicesForVehiclesSpecification()
    {
        AddInclude(device => device.Category);
        ApplyCriteria(device => !device.IsDecommissioned);
        ApplyOrderBy(devices => devices.OrderBy(device => device.NormalizedInventoryNumber));
    }
}