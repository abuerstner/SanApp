using System;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Specifications;

namespace SanApp.Application.MedicalDevices;

public sealed class MedicalDeviceCategoriesSpecification : Specification<MedicalDeviceCategory>
{
    public MedicalDeviceCategoriesSpecification(bool includeInactive, Guid? selectedCategoryId)
    {
        if (!includeInactive)
        {
            if (selectedCategoryId is Guid id)
            {
                var categoryId = new MedicalDeviceCategoryId(id);
                ApplyCriteria(category => category.IsActive || category.Id == categoryId);
            }
            else
            {
                ApplyCriteria(category => category.IsActive);
            }
        }

        ApplyOrderBy(categories => categories.OrderBy(category => category.NormalizedName));
    }
}