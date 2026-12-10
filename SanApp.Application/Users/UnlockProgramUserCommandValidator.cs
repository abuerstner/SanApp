using FluentValidation;

namespace SanApp.Application.Users;

public sealed class UnlockProgramUserCommandValidator : AbstractValidator<UnlockProgramUserCommand>
{
    public UnlockProgramUserCommandValidator() =>
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
}
