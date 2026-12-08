using FluentValidation;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class CreateProgramUserCommandValidator : AbstractValidator<CreateProgramUserCommand>
{
    public CreateProgramUserCommandValidator()
    {
        RuleFor(command => command.Email)
            .Must(value => EmailAddress.TryCreate(value, out _))
            .WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
        RuleFor(command => command.FirstName)
            .NotEmpty()
            .WithMessage("Geben Sie einen Vornamen ein.");
        RuleFor(command => command.LastName)
            .NotEmpty()
            .WithMessage("Geben Sie einen Nachnamen ein.");
    }
}
