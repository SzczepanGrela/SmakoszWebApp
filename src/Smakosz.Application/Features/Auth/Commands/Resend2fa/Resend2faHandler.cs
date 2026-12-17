using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;

namespace Smakosz.Application.Features.Auth.Commands.Resend2fa;

public class Resend2faHandler(ISmakoszDbContext db, ILoginTwoFactorService twoFactor)
    : IRequestHandler<Resend2faCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(Resend2faCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant() && !u.IsDeleted, cancellationToken);

        return user is null
            ? DomainErrors.Auth.InvalidVerificationCode
            : await twoFactor.ResendAsync(user, request.ChallengeToken, cancellationToken);
    }
}
