using FluentValidation;

namespace SanApp.Application.Users;

public sealed class LockProgramUserCommandValidator : AbstractValidator<LockProgramUserCommand>
{
    public LockProgramUserCommandValidator() =>
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
}
