using FluentValidation;

namespace SanApp.Application.Identity;

public static class PasswordValidationRules
{
    public static IRuleBuilderOptions<T, string> MustMeetSharedPolicy<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .MinimumLength(12)
            .WithMessage("Das Passwort muss mindestens 12 Zeichen lang sein.")
            .Matches("[A-Z]")
            .WithMessage("Das Passwort muss mindestens einen Großbuchstaben enthalten.")
            .Matches("[a-z]")
            .WithMessage("Das Passwort muss mindestens einen Kleinbuchstaben enthalten.")
            .Matches("[0-9]")
            .WithMessage("Das Passwort muss mindestens eine Zahl enthalten.")
            .Matches("[^a-zA-Z0-9]")
            .WithMessage("Das Passwort muss mindestens ein Sonderzeichen enthalten.");
}
