using FluentValidation;

namespace SanApp.Application.Roles;

public sealed class GetRoleDetailsQueryValidator : AbstractValidator<GetRoleDetailsQuery>
{
    public GetRoleDetailsQueryValidator() => RuleFor(query => query.RoleId)
        .NotEmpty()
        .WithMessage("Wählen Sie eine gültige Rolle aus.");
}
