using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class RemoveRoleFromUserCommandValidator : AbstractValidator<RemoveRoleFromUserCommand>
{
    public RemoveRoleFromUserCommandValidator()
    {
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Wählen Sie einen gültigen Benutzer aus.");
        RuleFor(command => command.RoleId).NotEmpty().WithMessage("Wählen Sie eine gültige Rolle aus.");
    }
}
