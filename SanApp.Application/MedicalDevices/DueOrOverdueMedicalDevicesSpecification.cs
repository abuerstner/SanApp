using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class DueOrOverdueMedicalDevicesSpecification : Specification<MedicalDevice>
{
    public DueOrOverdueMedicalDevicesSpecification()
    {
        AddInclude(device => device.Category);
        ApplyCriteria(device => device.Status == DeviceStatus.DueSoon || device.Status == DeviceStatus.Overdue);
        ApplyOrderBy(devices => devices
            .OrderBy(device => device.NextInspectionDueDate)
            .ThenBy(device => device.NormalizedInventoryNumber));
    }
}