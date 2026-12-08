using FluentValidation;

namespace SanApp.Application.Identity;

public sealed class SignInCommandValidator : AbstractValidator<SignInCommand>
{
    public SignInCommandValidator()
    {
        RuleFor(command => command.Email)
            .NotEmpty()
            .WithMessage("Geben Sie Ihre E-Mail-Adresse ein.")
            .EmailAddress()
            .WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
        RuleFor(command => command.Password)
            .NotEmpty()
            .WithMessage("Geben Sie Ihr Passwort ein.");
    }
}
