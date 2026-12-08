using FluentValidation;

namespace SanApp.Application.Users;

public sealed class DeleteProgramUserCommandValidator : AbstractValidator<DeleteProgramUserCommand>
{
    public DeleteProgramUserCommandValidator() =>
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
}
