using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Users;
using SanApp.Web.Components.Pages.Account;
using SanApp.Web.Components.Pages.Users;
using SanApp.Web.Validation;
using Xunit;

namespace SanApp.Web.Tests.Users;

public sealed class ProgramUserPagesTests
{
    [Fact]
    public void User_form_displays_german_labels_and_invitation_action()
    {
        using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());

        var page = context.Render<ProgramUserForm>();

        Assert.Contains("Benutzer einladen", page.Markup);
        Assert.Contains("E-Mail-Adresse", page.Markup);
        Assert.Contains("Vorname", page.Markup);
        Assert.Contains("Nachname", page.Markup);
        Assert.Contains("Speichern", page.Markup);
    }

    [Fact]
    public void Invitation_activation_form_displays_password_fields_and_german_guidance()
    {
        using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());

        var page = context.Render<AcceptInvitation>();

        Assert.Contains("Benutzerkonto aktivieren", page.Markup);
        Assert.Contains("Passwort", page.Markup);
        Assert.Contains("Passwort bestätigen", page.Markup);
        Assert.Contains("Einladung annehmen", page.Markup);
    }

    [Theory]
    [InlineData("lowercasepassword123!", "Das Passwort muss mindestens einen Großbuchstaben enthalten.")]
    [InlineData("UPPERCASEPASSWORD123!", "Das Passwort muss mindestens einen Kleinbuchstaben enthalten.")]
    [InlineData("NoDigitsPassword!", "Das Passwort muss mindestens eine Zahl enthalten.")]
    [InlineData("NoSpecialCharacter123", "Das Passwort muss mindestens ein Sonderzeichen enthalten.")]
    public async Task Invitation_form_displays_shared_password_validation_errors(
        string password,
        string expectedError)
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(CreateValidatingMediator().Object);
        var identityUserId = Guid.NewGuid();
        context.Services.GetRequiredService<NavigationManager>()
            .NavigateTo($"/account/activate?uid={identityUserId}&generation=1&token=protected-token");

        var page = context.Render<AcceptInvitation>();
        var editForm = page.FindComponent<EditForm>().Instance;
        var model = Assert.IsType<AcceptInvitation.InvitationFormModel>(editForm.Model);
        model.Password = password;
        model.ConfirmPassword = password;

        await page.Find("form").SubmitAsync().ConfigureAwait(true);

        Assert.Contains(expectedError, page.Markup);
    }

    [Fact]
    public async Task User_list_hides_management_actions_without_manage_permission()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.UsersView);
        context.Services.AddSingleton(CreateUserListMediator().Object);

        var page = context.Render<ProgramUsers>();

        Assert.Contains("Test Benutzer", page.Markup);
        Assert.DoesNotContain("Benutzer einladen", page.Markup);
        Assert.DoesNotContain("Löschen", page.Markup);
    }

    [Fact]
    public async Task User_deletion_is_not_dispatched_when_confirmation_is_cancelled()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        authorization.SetPolicies(PermissionCatalog.UsersView, PermissionCatalog.UsersManage);
        var mediator = CreateUserListMediator();
        context.Services.AddSingleton(mediator.Object);
        var dialogProvider = context.Render<MudBlazor.MudDialogProvider>();
        var page = context.Render<ProgramUsers>();

        page.FindAll("button").Single(button => button.TextContent.Contains("Löschen", StringComparison.Ordinal)).Click();
        dialogProvider.FindAll("button")
            .Single(button => button.TextContent.Contains("Abbrechen", StringComparison.Ordinal))
            .Click();

        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<Guid>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Mock<IMediator> CreateUserListMediator()
    {
        var user = new ProgramUserDetailsResult(
            Guid.NewGuid(), "user@example.test", "Test", "Benutzer", ProgramUserStatus.Active,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var result = OperationResult<ProgramUserListResult>.Success(new([user], 1, 50));
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<ProgramUserListResult>>(
                It.IsAny<IQuery<OperationResult<ProgramUserListResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        return mediator;
    }

    private static Mock<IMediator> CreateValidatingMediator()
    {
        var mediator = new Mock<IMediator>();
        var validator = new AcceptUserInvitationCommandValidator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .Returns((ICommand<OperationResult> command, CancellationToken _) =>
            {
                var validation = validator.Validate(Assert.IsType<AcceptUserInvitationCommand>(command));
                var result = validation.IsValid
                    ? OperationResult.Success()
                    : OperationResult.Failure(validation.Errors
                        .Select(error => new ResultError("Validation.Failed", error.ErrorMessage, ResultErrorType.Validation))
                        .ToArray());
                return Task.FromResult(result);
            });
        return mediator;
    }
}
