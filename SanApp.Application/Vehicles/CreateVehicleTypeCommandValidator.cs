using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class CreateVehicleTypeCommandValidator : AbstractValidator<CreateVehicleTypeCommand>
{
    public CreateVehicleTypeCommandValidator() => RuleFor(command => command.Name).NotEmpty().MaximumLength(100);
}