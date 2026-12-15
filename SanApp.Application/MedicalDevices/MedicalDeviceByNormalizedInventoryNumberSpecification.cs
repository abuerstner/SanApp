using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceByNormalizedInventoryNumberSpecification : Specification<MedicalDevice>
{
    public MedicalDeviceByNormalizedInventoryNumberSpecification(
        string normalizedInventoryNumber,
        MedicalDeviceId? excludedDeviceId = null)
    {
        ApplyCriteria(device => device.NormalizedInventoryNumber == normalizedInventoryNumber
            && (excludedDeviceId == null || device.Id != excludedDeviceId.Value));
    }
}