using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class AssignRoleToUserCommandValidator : AbstractValidator<AssignRoleToUserCommand>
{
    public AssignRoleToUserCommandValidator()
    {
        RuleFor(command => command.ProgramUserId).NotEmpty().WithMessage("Wählen Sie einen gültigen Benutzer aus.");
        RuleFor(command => command.RoleId).NotEmpty().WithMessage("Wählen Sie eine gültige Rolle aus.");
    }
}
