using FluentValidation;

namespace SanApp.Application.Users;

public sealed class GetProgramUsersQueryValidator : AbstractValidator<GetProgramUsersQuery>
{
    public GetProgramUsersQueryValidator()
    {
        RuleFor(query => query.PageNumber).InclusiveBetween(1, 100_000)
            .WithMessage("Die Seitennummer muss zwischen 1 und 100000 liegen.");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100)
            .WithMessage("Die Seitengröße muss zwischen 1 und 100 liegen.");
    }
}
