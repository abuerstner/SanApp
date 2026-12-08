using SanApp.Application.Identity;
using Xunit;

namespace SanApp.Application.Tests.Identity;

public sealed class ChangeBootstrapPasswordTests
{
    [Fact]
    public void Validate_accepts_password_with_all_required_character_classes()
    {
        var validator = new ChangeBootstrapPasswordCommandValidator();

        var result = validator.Validate(new ChangeBootstrapPasswordCommand(
            "Current-Password1!",
            "New-Password123!",
            "New-Password123!"));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Short1!", "Das Passwort muss mindestens 12 Zeichen lang sein.")]
    [InlineData("lowercasepassword1!", "Das Passwort muss mindestens einen Großbuchstaben enthalten.")]
    [InlineData("UPPERCASEPASSWORD1!", "Das Passwort muss mindestens einen Kleinbuchstaben enthalten.")]
    [InlineData("NoDigitsPassword!", "Das Passwort muss mindestens eine Zahl enthalten.")]
    [InlineData("NoSpecialCharacter123", "Das Passwort muss mindestens ein Sonderzeichen enthalten.")]
    public void Validate_rejects_password_missing_length_or_required_character_class_with_german_feedback(
        string password,
        string expectedError)
    {
        var validator = new ChangeBootstrapPasswordCommandValidator();

        var result = validator.Validate(new ChangeBootstrapPasswordCommand("Current-Password1!", password, password));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage == expectedError);
    }
}
