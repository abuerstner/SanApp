using Moq;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using Xunit;

namespace SanApp.Application.Tests.Identity;

public sealed class SignInCommandTests
{
    [Fact]
    public async Task Handle_delegates_credentials_without_exposing_them_in_the_outcome()
    {
        var authenticationService = new Mock<IIdentityAuthenticationService>();
        authenticationService.Setup(service => service.SignInAsync(
                "user@example.org",
                "Correct-Horse1!",
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<SignInOutcome>.Success(new SignInOutcome(true)));
        var handler = new SignInCommandHandler(authenticationService.Object);

        var result = await handler.Handle(
            new SignInCommand("user@example.org", "Correct-Horse1!", true),
            CancellationToken.None).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.MustChangeBootstrapPassword);
        authenticationService.VerifyAll();
    }
}
