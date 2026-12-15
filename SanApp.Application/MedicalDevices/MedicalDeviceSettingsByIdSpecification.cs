using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceSettingsByIdSpecification : Specification<MedicalDeviceSettings>
{
    public MedicalDeviceSettingsByIdSpecification(int id) => ApplyCriteria(settings => settings.Id == id);
}