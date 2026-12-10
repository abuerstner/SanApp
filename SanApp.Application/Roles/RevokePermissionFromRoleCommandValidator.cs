using FluentValidation;
using SanApp.Application.Permissions;

namespace SanApp.Application.Roles;

public sealed class RevokePermissionFromRoleCommandValidator : AbstractValidator<RevokePermissionFromRoleCommand>
{
    public RevokePermissionFromRoleCommandValidator()
    {
        RuleFor(command => command.RoleId).NotEmpty().WithMessage("Wählen Sie eine gültige Rolle aus.");
        RuleFor(command => command.PermissionKey)
            .Must(key => PermissionCatalog.All.Any(permission => permission.Key == key))
            .WithMessage("Wählen Sie eine verfügbare Berechtigung aus.");
    }
}
