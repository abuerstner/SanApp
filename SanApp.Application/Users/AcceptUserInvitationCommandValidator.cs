using FluentValidation;
using SanApp.Application.Identity;

namespace SanApp.Application.Users;

public sealed class AcceptUserInvitationCommandValidator : AbstractValidator<AcceptUserInvitationCommand>
{
    public AcceptUserInvitationCommandValidator()
    {
        RuleFor(command => command.IdentityUserId).NotEmpty().WithMessage("Der Einladungslink ist ungültig.");
        RuleFor(command => command.Generation).GreaterThan(0).WithMessage("Der Einladungslink ist ungültig.");
        RuleFor(command => command.Token).NotEmpty().WithMessage("Der Einladungslink ist ungültig.");
        RuleFor(command => command.Password)
            .NotEmpty()
            .WithMessage("Geben Sie ein Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(command => command.ConfirmPassword)
            .Equal(command => command.Password)
            .WithMessage("Die Passwortbestätigung stimmt nicht überein.");
    }
}
