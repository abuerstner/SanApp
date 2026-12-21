using FluentValidation;
using SanApp.Domain.Common;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleCommandValidator : AbstractValidator<UpdateVehicleCommand>
{
    public UpdateVehicleCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.LicensePlate).NotEmpty().MaximumLength(30);
        RuleFor(command => command.RadioCallSign).NotEmpty().MaximumLength(100);
        RuleFor(command => command.VehicleTypeId).NotEmpty()
            .WithMessage("Wählen Sie einen aktiven Fahrzeugtyp aus.");
        RuleFor(command => command.Manufacturer).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Model).NotEmpty().MaximumLength(150);
        RuleFor(command => command.YearOfManufactureOrRegistration).GreaterThanOrEqualTo(1886)
            .WithMessage("Das Baujahr oder Erstzulassungsjahr ist ungültig.");
        RuleFor(command => command.CurrentMileage).Must(currentMileage => currentMileage is null or >= 0)
            .WithMessage("Der Kilometerstand darf nicht negativ sein.");
        RuleFor(command => command).Must(command =>
                ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType)
                && (!command.RemoveImage || command.ImageData is null))
            .WithMessage("Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
    }
}