using FluentValidation;

namespace SanApp.Application.Identity;

public sealed class CompletePasswordResetCommandValidator : AbstractValidator<CompletePasswordResetCommand>
{
    public CompletePasswordResetCommandValidator()
    {
        RuleFor(command => command.IdentityUserId)
            .NotEmpty().WithMessage("Der Wiederherstellungslink ist ungültig oder abgelaufen.");
        RuleFor(command => command.Token)
            .NotEmpty().WithMessage("Der Wiederherstellungslink ist ungültig oder abgelaufen.");
        RuleFor(command => command.NewPassword)
            .NotEmpty().WithMessage("Geben Sie ein neues Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(command => command.ConfirmPassword)
            .NotEmpty().WithMessage("Bestätigen Sie Ihr neues Passwort.")
            .Equal(command => command.NewPassword).WithMessage("Die Passwörter stimmen nicht überein.");
    }
}
