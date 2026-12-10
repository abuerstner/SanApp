using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    public DeleteRoleCommandValidator() => RuleFor(command => command.RoleId)
        .NotEmpty()
        .WithMessage("Wählen Sie eine gültige Rolle aus.");
}
