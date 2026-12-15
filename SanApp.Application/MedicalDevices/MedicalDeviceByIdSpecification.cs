using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceByIdSpecification : Specification<MedicalDevice>
{
    public MedicalDeviceByIdSpecification(MedicalDeviceId id, bool includeInspections = false)
    {
        ApplyCriteria(device => device.Id == id);
        AddInclude(device => device.Category);
        if (includeInspections)
        {
            AddInclude(device => device.Inspections);
        }
    }
}