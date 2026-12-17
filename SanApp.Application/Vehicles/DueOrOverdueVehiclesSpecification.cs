using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class DueOrOverdueVehiclesSpecification : Specification<Vehicle>
{
    public DueOrOverdueVehiclesSpecification(DateOnly currentDate, int warningMonths)
    {
        if (warningMonths < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(warningMonths));
        }

        var monthsUntilMaxDate = (DateOnly.MaxValue.Year - currentDate.Year) * 12
            + DateOnly.MaxValue.Month - currentDate.Month;
        var warningEndDate = warningMonths > monthsUntilMaxDate
            ? DateOnly.MaxValue
            : currentDate.AddMonths(warningMonths);
        AddInclude(vehicle => vehicle.VehicleType);
        ApplyCriteria(vehicle => !vehicle.IsDecommissioned
            && (vehicle.NextTechnicalInspectionDueDate <= warningEndDate
                || vehicle.NextMaintenanceDueDate <= warningEndDate));
        ApplyOrderBy(vehicles => vehicles
            .OrderBy(vehicle => vehicle.NextTechnicalInspectionDueDate)
            .ThenBy(vehicle => vehicle.NormalizedLicensePlate));
    }
}