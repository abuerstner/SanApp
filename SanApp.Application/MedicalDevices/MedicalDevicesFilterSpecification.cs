using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDevicesFilterSpecification : Specification<MedicalDevice>
{
    public MedicalDevicesFilterSpecification(
        string? searchText,
        DeviceStatus? status,
        Guid? categoryId,
        string? location,
        string? sortBy,
        bool descending,
        int pageNumber,
        int pageSize)
    {
        AddInclude(device => device.Category);
        var normalizedSearch = string.IsNullOrWhiteSpace(searchText) ? null : searchText.Trim().ToUpperInvariant();
        if (normalizedSearch is not null)
        {
            ApplyCriteria(device => device.NormalizedInventoryNumber.Contains(normalizedSearch)
                || device.NormalizedSerialNumber.Contains(normalizedSearch)
                || device.NormalizedManufacturer.Contains(normalizedSearch)
                || device.NormalizedModel.Contains(normalizedSearch)
                || device.Category.NormalizedName.Contains(normalizedSearch));
        }

        if (status.HasValue)
        {
            ApplyCriteria(device => device.Status == status.Value);
        }

        if (categoryId is Guid selectedCategoryId)
        {
            var selectedCategory = new MedicalDeviceCategoryId(selectedCategoryId);
            ApplyCriteria(device => device.CategoryId == selectedCategory);
        }

        if (!string.IsNullOrWhiteSpace(location))
        {
            var normalizedLocation = location.Trim().ToUpperInvariant();
            ApplyCriteria(device => device.NormalizedLocationLabel == normalizedLocation);
        }

        ApplySorting(sortBy, descending);
        ApplyPaging(checked((pageNumber - 1) * pageSize), pageSize);
    }

    private void ApplySorting(string? sortBy, bool descending)
    {
        var property = sortBy?.Trim().ToUpperInvariant();
        if (property == "DUEDATE")
        {
            if (descending)
            {
                ApplyOrderByDescending(devices => devices.OrderByDescending(device => device.NextInspectionDueDate));
                return;
            }

            ApplyOrderBy(devices => devices.OrderBy(device => device.NextInspectionDueDate));
            return;
        }

        if (property == "CATEGORY")
        {
            if (descending)
            {
                ApplyOrderByDescending(devices => devices.OrderByDescending(device => device.Category.NormalizedName).ThenBy(device => device.NormalizedInventoryNumber));
                return;
            }

            ApplyOrderBy(devices => devices.OrderBy(device => device.Category.NormalizedName).ThenBy(device => device.NormalizedInventoryNumber));
            return;
        }

        if (descending)
        {
            ApplyOrderByDescending(devices => devices.OrderByDescending(device => device.NormalizedInventoryNumber));
            return;
        }

        ApplyOrderBy(devices => devices.OrderBy(device => device.NormalizedInventoryNumber));
    }
}