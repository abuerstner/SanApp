using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application.Identity;
using SanApp.Web.Components.Pages.Account;
using SanApp.Web.Components.Pages.Roles;
using SanApp.Web.Components.Pages.Users;

namespace SanApp.Web.Validation;

public sealed class SignInFormModelValidator : AbstractValidator<Login.SignInFormModel>
{
    public SignInFormModelValidator()
    {
        RuleFor(model => model.Email)
            .NotEmpty().WithMessage("Geben Sie Ihre E-Mail-Adresse ein.")
            .EmailAddress().WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
        RuleFor(model => model.Password)
            .NotEmpty().WithMessage("Geben Sie Ihr Passwort ein.");
    }
}

public sealed class InvitationFormModelValidator : AbstractValidator<AcceptInvitation.InvitationFormModel>
{
    public InvitationFormModelValidator()
    {
        RuleFor(model => model.Password)
            .NotEmpty().WithMessage("Geben Sie ein Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(model => model.ConfirmPassword)
            .NotEmpty().WithMessage("Bestätigen Sie Ihr Passwort.")
            .Equal(model => model.Password).WithMessage("Die Passwörter stimmen nicht überein.");
    }
}

public sealed class BootstrapPasswordFormModelValidator : AbstractValidator<ChangeBootstrapPassword.BootstrapPasswordFormModel>
{
    public BootstrapPasswordFormModelValidator()
    {
        RuleFor(model => model.CurrentPassword)
            .NotEmpty().WithMessage("Geben Sie Ihr aktuelles Passwort ein.");
        RuleFor(model => model.NewPassword)
            .NotEmpty().WithMessage("Geben Sie ein neues Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(model => model.ConfirmPassword)
            .NotEmpty().WithMessage("Bestätigen Sie das neue Passwort.")
            .Equal(model => model.NewPassword).WithMessage("Die Passwörter stimmen nicht überein.");
    }
}

public sealed class ProgramUserFormModelValidator : AbstractValidator<ProgramUserForm.ProgramUserFormModel>
{
    public ProgramUserFormModelValidator()
    {
        RuleFor(model => model.Email)
            .NotEmpty().WithMessage("Geben Sie eine E-Mail-Adresse ein.")
            .EmailAddress().WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
        RuleFor(model => model.FirstName)
            .NotEmpty().WithMessage("Geben Sie einen Vornamen ein.");
        RuleFor(model => model.LastName)
            .NotEmpty().WithMessage("Geben Sie einen Nachnamen ein.");
    }
}

public sealed class RoleFormModelValidator : AbstractValidator<RoleForm.RoleFormModel>
{
    public RoleFormModelValidator()
    {
        RuleFor(model => model.Name)
            .NotEmpty().WithMessage("Geben Sie einen Rollennamen ein.")
            .MaximumLength(100).WithMessage("Der Rollenname darf höchstens 100 Zeichen enthalten.");
    }
}

public sealed class ForgotPasswordFormModelValidator : AbstractValidator<ForgotPassword.ForgotPasswordFormModel>
{
    public ForgotPasswordFormModelValidator()
    {
        RuleFor(model => model.Email)
            .NotEmpty().WithMessage("Geben Sie Ihre E-Mail-Adresse ein.")
            .EmailAddress().WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
    }
}

public sealed class PasswordResetFormModelValidator : AbstractValidator<PasswordReset.PasswordResetFormModel>
{
    public PasswordResetFormModelValidator()
    {
        RuleFor(model => model.Password)
            .NotEmpty().WithMessage("Geben Sie ein neues Passwort ein.")
            .MustMeetSharedPolicy();
        RuleFor(model => model.ConfirmPassword)
            .NotEmpty().WithMessage("Bestätigen Sie Ihr neues Passwort.")
            .Equal(model => model.Password).WithMessage("Die Passwörter stimmen nicht überein.");
    }
}

public static class FormValidationServiceCollectionExtensions
{
    public static IServiceCollection AddFormValidation(this IServiceCollection services)
    {
        services.AddScoped<IValidator<Login.SignInFormModel>, SignInFormModelValidator>();
        services.AddScoped<IValidator<AcceptInvitation.InvitationFormModel>, InvitationFormModelValidator>();
        services.AddScoped<IValidator<ChangeBootstrapPassword.BootstrapPasswordFormModel>, BootstrapPasswordFormModelValidator>();
        services.AddScoped<IValidator<ProgramUserForm.ProgramUserFormModel>, ProgramUserFormModelValidator>();
        services.AddScoped<IValidator<RoleForm.RoleFormModel>, RoleFormModelValidator>();
        services.AddScoped<IValidator<ForgotPassword.ForgotPasswordFormModel>, ForgotPasswordFormModelValidator>();
        services.AddScoped<IValidator<PasswordReset.PasswordResetFormModel>, PasswordResetFormModelValidator>();
        return services;
    }
}
