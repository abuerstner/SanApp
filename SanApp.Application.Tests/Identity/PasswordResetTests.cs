using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using Xunit;

namespace SanApp.Application.Tests.Identity;

public sealed class PasswordResetTests
{
    [Fact]
    public async Task Request_handler_returns_identical_neutral_result_for_known_and_unknown_accounts()
    {
        var resetService = new Mock<IPasswordResetService>();
        resetService.Setup(service => service.RequestAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new RequestPasswordResetCommandHandler(resetService.Object, NullLogger<RequestPasswordResetCommandHandler>.Instance);

        var known = await handler.Handle(
            new RequestPasswordResetCommand("active@example.org", "192.0.2.10"), CancellationToken.None).ConfigureAwait(true);
        var unknown = await handler.Handle(
            new RequestPasswordResetCommand("unknown@example.org", "192.0.2.10"), CancellationToken.None).ConfigureAwait(true);

        Assert.True(known.IsSuccess);
        Assert.True(unknown.IsSuccess);
        Assert.Equal(known.Value, unknown.Value);
        Assert.Equal(PasswordResetRequestResult.NeutralMessage, known.Value!.Message);
    }

    [Fact]
    public async Task Request_handler_keeps_neutral_result_when_the_rate_store_or_delivery_fails()
    {
        var resetService = new Mock<IPasswordResetService>();
        resetService.Setup(service => service.RequestAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "PasswordReset.Unavailable", "Reset unavailable.", ResultErrorType.Unavailable)));
        var handler = new RequestPasswordResetCommandHandler(resetService.Object, NullLogger<RequestPasswordResetCommandHandler>.Instance);

        var result = await handler.Handle(
            new RequestPasswordResetCommand("active@example.org", "192.0.2.10"), CancellationToken.None).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal(PasswordResetRequestResult.NeutralMessage, result.Value!.Message);
    }

    [Theory]
    [InlineData("Short1!", "Das Passwort muss mindestens 12 Zeichen lang sein.")]
    [InlineData("UPPERCASEPASSWORD123!", "Das Passwort muss mindestens einen Kleinbuchstaben enthalten.")]
    [InlineData("lowercasepassword123!", "Das Passwort muss mindestens einen Großbuchstaben enthalten.")]
    [InlineData("NoDigitsPassword!", "Das Passwort muss mindestens eine Zahl enthalten.")]
    [InlineData("NoSpecialCharacter123", "Das Passwort muss mindestens ein Sonderzeichen enthalten.")]
    public void Complete_validator_rejects_passwords_that_violate_the_shared_policy(string password, string expectedError)
    {
        var validator = new CompletePasswordResetCommandValidator();
        var result = validator.Validate(new CompletePasswordResetCommand(
            Guid.NewGuid(), "token", password, password));

        Assert.Contains(result.Errors, error => error.ErrorMessage == expectedError);
    }

    [Fact]
    public void Complete_validator_accepts_password_meeting_the_shared_policy()
    {
        var validator = new CompletePasswordResetCommandValidator();

        var result = validator.Validate(new CompletePasswordResetCommand(
            Guid.NewGuid(), "token", "ValidPassword123!", "ValidPassword123!"));

        Assert.True(result.IsValid);
    }
}
