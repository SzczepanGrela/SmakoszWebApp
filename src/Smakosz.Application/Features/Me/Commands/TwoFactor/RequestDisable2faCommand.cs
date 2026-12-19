using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Enums;

namespace Smakosz.Application.Features.Me.Commands.TwoFactor;

public record RequestDisable2faCommand(string Password) : IRequest<ErrorOr<Success>>;

public class RequestDisable2faHandler(
    ISmakoszDbContext db,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    IVerificationCodeService verificationCodes,
    IEmailService email) : IRequestHandler<RequestDisable2faCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(RequestDisable2faCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not int userId)
            return DomainErrors.Auth.InvalidCredentials;

        var user = await db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId && !u.IsDeleted, cancellationToken);
        if (user is null)
            return DomainErrors.User.NotFound;

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
            return DomainErrors.Auth.InvalidCredentials;

        if (!user.Is2faEnabled)
            return DomainErrors.Auth.TwoFactorNotEnabled;

        var previousCodes = await db.VerificationCodes
            .Where(vc => vc.UserId == userId && vc.Type == VerificationCodeType.TwoFactorDisable)
            .ToListAsync(cancellationToken);
        if (previousCodes.Any(vc => vc.CreatedAt > DateTime.UtcNow.AddMinutes(-1)))
            return DomainErrors.Auth.TwoFactorDisableCodeLimited;

        db.VerificationCodes.RemoveRange(previousCodes);
        var code = await verificationCodes.CreateCodeAsync(
            userId, VerificationCodeType.TwoFactorDisable, TimeSpan.FromMinutes(10), cancellationToken);
        await email.SendTwoFactorDisableCodeAsync(user.Email, code, cancellationToken);

        return Result.Success;
    }
}
