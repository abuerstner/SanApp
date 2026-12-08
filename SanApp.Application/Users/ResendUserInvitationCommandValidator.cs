using FluentValidation;

namespace SanApp.Application.Users;

public sealed class ResendUserInvitationCommandValidator : AbstractValidator<ResendUserInvitationCommand>
{
    public ResendUserInvitationCommandValidator() =>
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
}
