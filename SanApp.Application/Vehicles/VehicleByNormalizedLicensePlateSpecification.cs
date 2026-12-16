using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehicleByNormalizedLicensePlateSpecification : Specification<Vehicle>
{
    public VehicleByNormalizedLicensePlateSpecification(string normalizedLicensePlate, VehicleId? excludingId = null)
    {
        if (excludingId is { } vehicleId)
        {
            ApplyCriteria(vehicle => vehicle.NormalizedLicensePlate == normalizedLicensePlate && vehicle.Id != vehicleId);
        }
        else
        {
            ApplyCriteria(vehicle => vehicle.NormalizedLicensePlate == normalizedLicensePlate);
        }
    }
}