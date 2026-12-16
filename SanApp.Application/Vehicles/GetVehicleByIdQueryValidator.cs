using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleByIdQueryValidator : AbstractValidator<GetVehicleByIdQuery>
{
    public GetVehicleByIdQueryValidator() => RuleFor(query => query.VehicleId).NotEmpty();
}