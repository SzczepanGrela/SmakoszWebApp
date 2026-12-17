using FluentValidation;

namespace Smakosz.Application.Features.Auth.Commands.Resend2fa;

public sealed class Resend2faValidator : AbstractValidator<Resend2faCommand>
{
    public Resend2faValidator()
    {
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(255);
    }
}
