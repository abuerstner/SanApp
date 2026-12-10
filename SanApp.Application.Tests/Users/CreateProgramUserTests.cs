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

public sealed class CreateProgramUserTests
{
    [Fact]
    public void Validator_requires_valid_email_and_both_names_with_german_feedback()
    {
        var validator = new CreateProgramUserCommandValidator();

        var result = validator.Validate(new CreateProgramUserCommand("invalid", "", ""));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage == "Geben Sie eine gültige E-Mail-Adresse ein.");
        Assert.Contains(result.Errors, error => error.ErrorMessage == "Geben Sie einen Vornamen ein.");
        Assert.Contains(result.Errors, error => error.ErrorMessage == "Geben Sie einen Nachnamen ein.");
    }

    [Fact]
    public async Task Handler_creates_identity_and_invited_domain_user_for_manager()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var users = new Mock<IRepository<ProgramUser>>();
        users.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProgramUser?)null);
        ProgramUser? addedUser = null;
        users.Setup(repository => repository.AddAsync(
                It.IsAny<ProgramUser>(), It.IsAny<CancellationToken>()))
            .Callback<ProgramUser, CancellationToken>((user, _) => addedUser = user)
            .Returns(Task.CompletedTask);
        var identityService = new Mock<IProgramUserIdentityService>();
        var identityUserId = Guid.NewGuid();
        identityService.Setup(service => service.CreatePendingUserAsync(
                It.IsAny<ProgramUserId>(),
                It.IsAny<EmailAddress>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<Guid>.Success(identityUserId));
        var unitOfWork = TransactionalUnitOfWork();
        var handler = new CreateProgramUserCommandHandler(
            authorization.Object,
            users.Object,
            identityService.Object,
            unitOfWork.Object);

        var result = await handler.Handle(
            new CreateProgramUserCommand("Test@Example.com", " Ada ", "Lovelace "),
            cancellationToken).ConfigureAwait(true);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("test@example.com", result.Value.Email);
        Assert.Equal(ProgramUserStatus.Invited, result.Value.Status);
        Assert.NotNull(addedUser);
        Assert.Equal(identityUserId, addedUser.IdentityUserId);
        identityService.Verify(service => service.CreatePendingUserAsync(
            It.IsAny<ProgramUserId>(),
            It.Is<EmailAddress>(email => email.Value == "test@example.com"),
            It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(service => service.EnsurePermissionAsync(
            PermissionCatalog.UsersManage,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handler_rejects_duplicate_email_without_creating_identity_user()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        Assert.True(EmailAddress.TryCreate("existing@example.com", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Existing", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var existingUser));
        var authorization = new Mock<ICurrentUserAuthorization>();
        authorization.Setup(service => service.EnsurePermissionAsync(
                PermissionCatalog.UsersManage,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        var users = new Mock<IRepository<ProgramUser>>();
        users.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<Specification<ProgramUser>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);
        var identityService = new Mock<IProgramUserIdentityService>();
        var handler = new CreateProgramUserCommandHandler(
            authorization.Object,
            users.Object,
            identityService.Object,
            TransactionalUnitOfWork().Object);

        var result = await handler.Handle(
            new CreateProgramUserCommand("EXISTING@example.com", "Other", "User"),
            cancellationToken).ConfigureAwait(true);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "Users.EmailAlreadyExists");
        identityService.Verify(service => service.CreatePendingUserAsync(
            It.IsAny<ProgramUserId>(), It.IsAny<EmailAddress>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Mock<IUnitOfWork> TransactionalUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<OperationResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<OperationResult>> operation, CancellationToken token) => operation(token));
        return unitOfWork;
    }
}
