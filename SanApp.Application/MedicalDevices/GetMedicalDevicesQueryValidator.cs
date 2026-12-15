using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDevicesQueryValidator : AbstractValidator<GetMedicalDevicesQuery>
{
    public GetMedicalDevicesQueryValidator()
    {
        RuleFor(query => query.SearchText).MaximumLength(200);
        RuleFor(query => query.CategoryId).Must(value => !value.HasValue || value.Value != Guid.Empty);
        RuleFor(query => query.Location).MaximumLength(200);
        RuleFor(query => query.SortBy).Must(value => string.IsNullOrWhiteSpace(value)
            || value.Equals("InventoryNumber", StringComparison.OrdinalIgnoreCase)
            || value.Equals("DueDate", StringComparison.OrdinalIgnoreCase)
            || value.Equals("Category", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Die Sortierung ist ungültig.");
        RuleFor(query => query.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.PageNumber)
            .Must((query, pageNumber) => (long)(pageNumber - 1) * query.PageSize <= int.MaxValue)
            .WithMessage("Die Seitenauswahl ist zu groß.");
        RuleFor(query => query.Status).IsInEnum();
    }
}