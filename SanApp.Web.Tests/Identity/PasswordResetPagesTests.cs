using System.Net;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using SanApp.Web.Components.Pages.Account;
using SanApp.Web.Validation;
using Xunit;

namespace SanApp.Web.Tests.Identity;

public sealed class PasswordResetPagesTests
{
    [Fact]
    public void Forgot_password_page_shows_german_neutral_request_form()
    {
        using var context = CreateContext();
        context.Services.AddSingleton(CreateRequestMediator().Object);

        var page = context.Render<ForgotPassword>();

        Assert.Contains("Passwort vergessen", page.Markup);
        Assert.Contains("E-Mail-Adresse", page.Markup);
        Assert.Contains("Wiederherstellungslink anfordern", page.Markup);
    }

    [Fact]
    public async Task Forgot_password_page_uses_direct_connection_ip_not_forwarded_header()
    {
        using var context = CreateContext();
        var mediator = CreateRequestMediator();
        context.Services.AddSingleton(mediator.Object);
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.10");
        httpContext.Request.Headers["X-Forwarded-For"] = "203.0.113.99";
        context.Services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor { HttpContext = httpContext });

        var page = context.Render<ForgotPassword>();
        var form = page.FindComponent<Microsoft.AspNetCore.Components.Forms.EditForm>().Instance;
        var model = Assert.IsType<ForgotPassword.ForgotPasswordFormModel>(form.Model);
        model.Email = "member@example.org";
        await page.Find("form").SubmitAsync().ConfigureAwait(true);

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<PasswordResetRequestResult>>>(command =>
                Assert.IsType<RequestPasswordResetCommand>(command).ClientIpAddress == "192.0.2.10"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains(PasswordResetRequestResult.NeutralMessage, page.Markup);
    }

    [Fact]
    public async Task Forgot_password_form_displays_german_email_validation()
    {
        using var context = CreateContext();
        context.Services.AddSingleton(CreateRequestMediator().Object);

        var page = context.Render<ForgotPassword>();
        await page.Find("form").SubmitAsync().ConfigureAwait(true);

        Assert.Contains("Geben Sie Ihre E-Mail-Adresse ein.", page.Markup);
    }

    [Fact]
    public async Task Reset_form_displays_password_policy_feedback()
    {
        using var context = CreateContext();
        context.Services.AddSingleton(CreateCompleteMediator().Object);
        context.Services.GetRequiredService<NavigationManager>()
            .NavigateTo($"/account/reset-password?uid={Guid.NewGuid()}&token=protected-token");

        var page = context.Render<PasswordReset>();
        var form = page.FindComponent<Microsoft.AspNetCore.Components.Forms.EditForm>().Instance;
        var model = Assert.IsType<PasswordReset.PasswordResetFormModel>(form.Model);
        model.Password = "NoDigitsPassword!";
        model.ConfirmPassword = model.Password;
        await page.Find("form").SubmitAsync().ConfigureAwait(true);

        Assert.Contains("Das Passwort muss mindestens eine Zahl enthalten.", page.Markup);
    }

    [Fact]
    public async Task Reset_page_shows_invalid_token_feedback()
    {
        using var context = CreateContext();
        var mediator = CreateCompleteMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError(
                "PasswordReset.InvalidOrExpired",
                "Der Wiederherstellungslink ist ungültig oder abgelaufen. Fordern Sie einen neuen Link an.",
                ResultErrorType.Validation)));
        context.Services.AddSingleton(mediator.Object);
        context.Services.GetRequiredService<NavigationManager>()
            .NavigateTo($"/account/reset-password?uid={Guid.NewGuid()}&token=protected-token");

        var page = context.Render<PasswordReset>();
        var form = page.FindComponent<Microsoft.AspNetCore.Components.Forms.EditForm>().Instance;
        var model = Assert.IsType<PasswordReset.PasswordResetFormModel>(form.Model);
        model.Password = "ValidPassword123!";
        model.ConfirmPassword = model.Password;
        await page.Find("form").SubmitAsync().ConfigureAwait(true);

        Assert.Contains("Der Wiederherstellungslink ist ungültig oder abgelaufen.", page.Markup);
    }

    private static BunitTestContext CreateContext()
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        });
        return context;
    }

    private static Mock<IMediator> CreateRequestMediator()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<PasswordResetRequestResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<PasswordResetRequestResult>.Success(
                new PasswordResetRequestResult(PasswordResetRequestResult.NeutralMessage)));
        return mediator;
    }

    private static Mock<IMediator> CreateCompleteMediator()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return mediator;
    }
}
