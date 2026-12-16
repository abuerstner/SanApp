using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleTypeCommandValidator : AbstractValidator<UpdateVehicleTypeCommand>
{
    public UpdateVehicleTypeCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(100);
    }
}