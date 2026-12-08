using System.Net;
using FluentValidation;

namespace SanApp.Application.Identity;

public sealed class RequestPasswordResetCommandValidator : AbstractValidator<RequestPasswordResetCommand>
{
    public RequestPasswordResetCommandValidator()
    {
        RuleFor(command => command.Email)
            .NotEmpty().WithMessage("Geben Sie Ihre E-Mail-Adresse ein.")
            .EmailAddress().WithMessage("Geben Sie eine gültige E-Mail-Adresse ein.");
        RuleFor(command => command.ClientIpAddress)
            .Must(address => IPAddress.TryParse(address, out _))
            .WithMessage("Die Anfrage konnte nicht verarbeitet werden.");
    }
}
