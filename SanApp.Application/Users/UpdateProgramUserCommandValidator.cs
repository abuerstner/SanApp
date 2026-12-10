using FluentValidation;

namespace SanApp.Application.Users;

public sealed class UpdateProgramUserCommandValidator : AbstractValidator<UpdateProgramUserCommand>
{
    public UpdateProgramUserCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
        RuleFor(command => command.FirstName).NotEmpty().WithMessage("Geben Sie einen Vornamen ein.");
        RuleFor(command => command.LastName).NotEmpty().WithMessage("Geben Sie einen Nachnamen ein.");
    }
}
