using SanApp.Domain.Specifications;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class VehiclesFilterSpecification : Specification<Vehicle>
{
    public VehiclesFilterSpecification(
        string? searchText,
        VehicleStatus? status,
        Guid? vehicleTypeId,
        string? sortBy,
        bool descending,
        int pageNumber,
        int pageSize)
    {
        AddInclude(vehicle => vehicle.VehicleType);
        var normalizedSearch = string.IsNullOrWhiteSpace(searchText) ? null : searchText.Trim().ToUpperInvariant();
        if (normalizedSearch is not null)
        {
            ApplyCriteria(vehicle => vehicle.NormalizedLicensePlate.Contains(normalizedSearch)
                || vehicle.RadioCallSign.ToUpper().Contains(normalizedSearch)
                || vehicle.Manufacturer.ToUpper().Contains(normalizedSearch)
                || vehicle.Model.ToUpper().Contains(normalizedSearch)
                || vehicle.VehicleType.NormalizedName.Contains(normalizedSearch));
        }

        if (status is { } selectedStatus)
        {
            ApplyCriteria(vehicle => vehicle.Status == selectedStatus);
        }

        if (vehicleTypeId is { } selectedTypeId)
        {
            var id = new VehicleTypeId(selectedTypeId);
            ApplyCriteria(vehicle => vehicle.VehicleTypeId == id);
        }

        ApplySorting(sortBy, descending);
        ApplyPaging(checked((pageNumber - 1) * pageSize), pageSize);
    }

    private void ApplySorting(string? sortBy, bool descending)
    {
        var property = sortBy?.Trim().ToUpperInvariant();
        if (property == "RADIOCALLSIGN")
        {
            ApplyOrder(
                vehicles => vehicles.OrderBy(item => item.RadioCallSign),
                vehicles => vehicles.OrderByDescending(item => item.RadioCallSign),
                descending);
        }
        else if (property == "TYPE")
        {
            ApplyOrder(
                vehicles => vehicles.OrderBy(item => item.VehicleType.NormalizedName),
                vehicles => vehicles.OrderByDescending(item => item.VehicleType.NormalizedName),
                descending);
        }
        else if (property == "MODEL")
        {
            ApplyOrder(vehicles => vehicles.OrderBy(item => item.Model), vehicles => vehicles.OrderByDescending(item => item.Model), descending);
        }
        else if (property == "STATUS")
        {
            ApplyOrder(vehicles => vehicles.OrderBy(item => item.Status), vehicles => vehicles.OrderByDescending(item => item.Status), descending);
        }
        else if (property == "INSPECTIONDUE")
        {
            ApplyOrder(
                vehicles => vehicles.OrderBy(item => item.NextTechnicalInspectionDueDate),
                vehicles => vehicles.OrderByDescending(item => item.NextTechnicalInspectionDueDate),
                descending);
        }
        else if (property == "MAINTENANCEDUE")
        {
            ApplyOrder(
                vehicles => vehicles.OrderBy(item => item.NextMaintenanceDueDate),
                vehicles => vehicles.OrderByDescending(item => item.NextMaintenanceDueDate),
                descending);
        }
        else
        {
            ApplyOrder(
                vehicles => vehicles.OrderBy(item => item.NormalizedLicensePlate),
                vehicles => vehicles.OrderByDescending(item => item.NormalizedLicensePlate),
                descending);
        }
    }

    private void ApplyOrder(
        Func<IQueryable<Vehicle>, IOrderedQueryable<Vehicle>> ascending,
        Func<IQueryable<Vehicle>, IOrderedQueryable<Vehicle>> descendingOrder,
        bool descending)
    {
        if (descending)
        {
            ApplyOrderByDescending(vehicles => descendingOrder(vehicles).ThenBy(vehicle => vehicle.NormalizedLicensePlate));
            return;
        }

        ApplyOrderBy(vehicles => ascending(vehicles).ThenBy(vehicle => vehicle.NormalizedLicensePlate));
    }
}