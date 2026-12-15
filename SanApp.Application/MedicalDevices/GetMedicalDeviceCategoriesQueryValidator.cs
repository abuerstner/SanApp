using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceCategoriesQueryValidator : AbstractValidator<GetMedicalDeviceCategoriesQuery>
{
    public GetMedicalDeviceCategoriesQueryValidator() =>
        RuleFor(query => query.SelectedCategoryId).Must(value => !value.HasValue || value.Value != Guid.Empty);
}