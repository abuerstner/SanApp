using FluentValidation;
using SanApp.Domain.Common;

namespace SanApp.Application.Vehicles;

public sealed class CreateVehicleCommandValidator : AbstractValidator<CreateVehicleCommand>
{
    public CreateVehicleCommandValidator()
    {
        RuleFor(command => command.LicensePlate).NotEmpty().MaximumLength(30);
        RuleFor(command => command.RadioCallSign).NotEmpty().MaximumLength(100);
        RuleFor(command => command.VehicleTypeId).NotEmpty()
            .WithMessage("Wählen Sie einen aktiven Fahrzeugtyp aus.");
        RuleFor(command => command.Manufacturer).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Model).NotEmpty().MaximumLength(150);
        RuleFor(command => command.YearOfManufactureOrRegistration).GreaterThanOrEqualTo(1886)
            .WithMessage("Das Baujahr oder Erstzulassungsjahr ist ungültig.");
        RuleFor(command => command.CurrentMileage).GreaterThanOrEqualTo(0)
            .WithMessage("Der Kilometerstand darf nicht negativ sein.");
        RuleFor(command => command).Must(command => ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType))
            .WithMessage("Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
    }
}