using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(command => command.RoleId).NotEmpty().WithMessage("Wählen Sie eine gültige Rolle aus.");
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(100)
            .WithMessage("Geben Sie einen Rollennamen mit höchstens 100 Zeichen ein.");
    }
}
