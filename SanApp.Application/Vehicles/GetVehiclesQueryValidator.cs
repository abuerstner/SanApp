using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class GetVehiclesQueryValidator : AbstractValidator<GetVehiclesQuery>
{
    private static readonly string[] SortOptions = [
        "LICENSEPLATE", "RADIOCALLSIGN", "TYPE", "MODEL", "STATUS", "INSPECTIONDUE", "MAINTENANCEDUE"];

    public GetVehiclesQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum().When(query => query.Status.HasValue);
        RuleFor(query => query.VehicleTypeId).NotEqual(Guid.Empty).When(query => query.VehicleTypeId.HasValue);
        RuleFor(query => query.SortBy)
            .Must(sortBy => string.IsNullOrWhiteSpace(sortBy)
                || SortOptions.Contains(sortBy.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage("Die Sortierung ist ungültig.");
        RuleFor(query => query.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 200);
    }
}