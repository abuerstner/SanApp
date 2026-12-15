using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceCategoryByIdSpecification : Specification<MedicalDeviceCategory>
{
    public MedicalDeviceCategoryByIdSpecification(MedicalDeviceCategoryId id) =>
        ApplyCriteria(category => category.Id == id);
}