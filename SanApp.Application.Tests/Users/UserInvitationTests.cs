using Moq;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Specifications;
using SanApp.Domain.Users;
using Xunit;

namespace SanApp.Application.Tests.Users;

public sealed class UserInvitationTests
{
    [Theory]
    [InlineData("short1!")]
    [InlineData("lowercasepassword1!")]
    [InlineData("UPPERCASEPASSWORD1!")]
    [InlineData("NoDigitsPassword!")]
    [InlineData("NoSpecialCharacter123")]
    public void Acceptance_validator_rejects_password_missing_a_shared_policy_requirement(string password)
    {
        var validator = new AcceptUserInvitationCommandValidator();

        var result = validator.Validate(new AcceptUserInvitationCommand(
            Guid.NewGuid(), 1, "protected-token", password, password));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.StartsWith("Das Passwort", StringComparison.Ordinal));
    }

    [Fact]
    public void Acceptance_validator_rejects_mismatched_confirmation()
    {
        var validator = new AcceptUserInvitationCommandValidator();

        var result = validator.Validate(new AcceptUserInvitationCommand(
            Guid.NewGuid(), 1, "protected-token", "Valid-Password123!", "Different-Password123!"));

        Assert.Contains(result.Errors, error => error.ErrorMessage == "Die Passwortbestätigung stimmt nicht überein.");
    }

    [Fact]
    public async Task Resend_handler_supersedes_old_generation_and_marks_delivery_sent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var previousInvitation = user.CreateInvitation(DateTimeOffset.UtcNow.AddMinutes(-2), TimeSpan.FromHours(72));
        Assert.NotNull(previousInvitation);
        var authorization = CreateAuthorizedManager();
        var repository = CreateUserRepository(user);
        var invitationService = new Mock<IUserInvitationService>();
        invitationService.SetupGet(service => service.InvitationLifetime).Returns(TimeSpan.FromHours(72));
        invitationService.Setup(service => service.SendInvitationAsync(
                user.IdentityUserId,
                user.Email.Value,
                user.FirstName,
                2,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var unitOfWork = CreateUnitOfWork();
        var invitationRepository = CreateInvitationRepository();
        var handler = new ResendUserInvitationCommandHandler(
            authorization.Object,
            repository.Object,
            invitationRepository.Object,
            invitationService.Object,
            unitOfWork.Object);

        var result = await handler.Handle(
            new ResendUserInvitationCommand(user.Id.Value), cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.Generation);
        Assert.Equal(UserInvitationStatus.Superseded, previousInvitation.Status);
        Assert.Equal(UserInvitationStatus.Sent, user.Invitations.Single(invitation => invitation.Generation == 2).Status);
        invitationRepository.Verify(repository => repository.AddAsync(
            It.Is<UserInvitation>(invitation => invitation.Generation == 2),
            It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Accept_handler_activates_user_only_after_identity_acceptance_succeeds()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var invitation = user.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72));
        Assert.NotNull(invitation);
        Assert.True(user.MarkInvitationSent(invitation.Id, DateTimeOffset.UtcNow));
        var repository = CreateUserRepository(user);
        var invitationService = new Mock<IUserInvitationService>();
        invitationService.Setup(service => service.AcceptInvitationAsync(
                user.IdentityUserId,
                invitation.Generation,
                "protected-token",
                "Secure-Password123!",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var handler = new AcceptUserInvitationCommandHandler(
            repository.Object,
            invitationService.Object,
            CreateUnitOfWork().Object);

        var result = await handler.Handle(new AcceptUserInvitationCommand(
            user.IdentityUserId,
            invitation.Generation,
            "protected-token",
            "Secure-Password123!",
            "Secure-Password123!"), cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProgramUserStatus.Active, user.Status);
        Assert.Equal(UserInvitationStatus.Accepted, invitation.Status);
    }

    [Fact]
    public async Task Resend_handler_returns_delivery_error_and_persists_failed_status()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = CreateUser();
        var authorization = CreateAuthorizedManager();
        var repository = CreateUserRepository(user);
        var invitationService = new Mock<IUserInvitationService>();
        invitationService.SetupGet(service => service.InvitationLifetime).Returns(TimeSpan.FromHours(72));
        invitationService.Setup(service => service.SendInvitationAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                    "Email.Unavailable", "Die Einladung konnte nicht versendet werden.", ResultErrorType.Unavailable)));
        var unitOfWork = CreateUnitOfWork();
        var invitationRepository = CreateInvitationRepository();
        var handler = new ResendUserInvitationCommandHandler(
            authorization.Object,
            repository.Object,
            invitationRepository.Object,
            invitationService.Object,
            unitOfWork.Object);

        var result = await handler.Handle(
            new ResendUserInvitationCommand(user.Id.Value), cancellationToken).ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Email.Unavailable");
        Assert.Equal(UserInvitationStatus.DeliveryFailed, Assert.Single(user.Invitations).Status);
        invitationRepository.Verify(repository => repository.AddAsync(
            It.IsAny<UserInvitation>(),
            It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<ICurrentUserAuthorization> CreateAuthorizedManager()
    {
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return authorization;
    }

    private static Mock<IRepository<ProgramUser>> CreateUserRepository(ProgramUser user)
    {
        var repository = new Mock<IRepository<ProgramUser>>();
        repository.Setup(service => service.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        return repository;
    }

    private static Mock<IRepository<UserInvitation>> CreateInvitationRepository()
    {
        var repository = new Mock<IRepository<UserInvitation>>();
        repository.Setup(service => service.AddAsync(
                It.IsAny<UserInvitation>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return repository;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(service => service.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        unitOfWork.Setup(service => service.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        return unitOfWork;
    }

    private static ProgramUser CreateUser()
    {
        Assert.True(EmailAddress.TryCreate("invited@example.com", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Invited", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user));
        Assert.NotNull(user);
        return user;
    }
}
