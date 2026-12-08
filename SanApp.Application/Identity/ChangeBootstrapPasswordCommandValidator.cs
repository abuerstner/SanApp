using FluentValidation;

namespace SanApp.Application.Identity;

public sealed class ChangeBootstrapPasswordCommandValidator : AbstractValidator<ChangeBootstrapPasswordCommand>
{
    public ChangeBootstrapPasswordCommandValidator()
    {
        RuleFor(command => command.CurrentPassword)
            .NotEmpty()
            .WithMessage("Geben Sie Ihr aktuelles Passwort ein.");
        RuleFor(command => command.NewPassword)
            .NotEmpty()
            .WithMessage("Geben Sie ein neues Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(command => command.ConfirmPassword)
            .Equal(command => command.NewPassword)
            .WithMessage("Die Passwortbestätigung stimmt nicht überein.");
    }
}
