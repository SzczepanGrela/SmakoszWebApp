using FluentValidation;

namespace Smakosz.Application.Features.Auth.Commands.Verify2fa;

public sealed class Verify2faValidator : AbstractValidator<Verify2faCommand>
{
    public Verify2faValidator()
    {
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(255);
        RuleFor(command => command.Code).NotEmpty().Matches("^[0-9]{6}$");
    }
}
