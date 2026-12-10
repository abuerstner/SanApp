using FluentValidation;

namespace SanApp.Application.Users;

public sealed class GetProgramUserDetailsQueryValidator : AbstractValidator<GetProgramUserDetailsQuery>
{
    public GetProgramUserDetailsQueryValidator() =>
        RuleFor(query => query.Id).NotEmpty().WithMessage("Der Benutzer wurde nicht angegeben.");
}
