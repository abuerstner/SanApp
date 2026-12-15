using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceCategoryByNormalizedNameSpecification : Specification<MedicalDeviceCategory>
{
    public MedicalDeviceCategoryByNormalizedNameSpecification(string normalizedName, MedicalDeviceCategoryId? excludedId = null)
    {
        ApplyCriteria(category => category.NormalizedName == normalizedName
            && (!excludedId.HasValue || category.Id != excludedId.Value));
    }
}