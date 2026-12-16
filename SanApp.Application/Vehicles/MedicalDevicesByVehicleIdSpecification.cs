using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class MedicalDevicesByVehicleIdSpecification : Specification<MedicalDevice>
{
    public MedicalDevicesByVehicleIdSpecification(VehicleId vehicleId)
    {
        AddInclude(device => device.Category);
        var reference = vehicleId.Value.ToString("D");
        ApplyCriteria(device => device.LocationOrAssignment.Type == DeviceAssignmentType.Vehicle
            && device.LocationOrAssignment.Reference == reference);
        ApplyOrderBy(devices => devices.OrderBy(device => device.NormalizedInventoryNumber));
    }
}