using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator() => RuleFor(command => command.Name)
        .NotEmpty()
        .MaximumLength(100)
        .WithMessage("Geben Sie einen Rollennamen mit höchstens 100 Zeichen ein.");
}
