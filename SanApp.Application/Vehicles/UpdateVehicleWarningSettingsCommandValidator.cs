using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleWarningSettingsCommandValidator : AbstractValidator<UpdateVehicleWarningSettingsCommand>
{
    public UpdateVehicleWarningSettingsCommandValidator() => RuleFor(command => command.WarningMonths).GreaterThanOrEqualTo(0);
}