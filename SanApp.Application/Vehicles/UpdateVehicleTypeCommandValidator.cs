using FluentValidation;
using SanApp.Domain.Common;

namespace SanApp.Application.Vehicles;

public sealed class UpdateVehicleTypeCommandValidator : AbstractValidator<UpdateVehicleTypeCommand>
{
    public UpdateVehicleTypeCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(100);
        RuleFor(command => command).Must(command => ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            .WithMessage("Das Defaultbild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
    }
}