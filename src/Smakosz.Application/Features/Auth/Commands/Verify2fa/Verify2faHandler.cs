using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Auth.Dtos;

namespace Smakosz.Application.Features.Auth.Commands.Verify2fa;

public class Verify2faHandler : IRequestHandler<Verify2faCommand, ErrorOr<AuthResultDto>>
{
    private readonly ISmakoszDbContext _db;
    private readonly ILoginTwoFactorService _twoFactor;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ISessionService _sessionService;

    public Verify2faHandler(ISmakoszDbContext db, ILoginTwoFactorService twoFactor, IJwtTokenService jwtTokenService, ISessionService sessionService)
    {
        _db = db;
        _twoFactor = twoFactor;
        _jwtTokenService = jwtTokenService;
        _sessionService = sessionService;
    }

    public async Task<ErrorOr<AuthResultDto>> Handle(Verify2faCommand request, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant() && !u.IsDeleted, cancellationToken);

        if (user is null)
            return DomainErrors.Auth.InvalidVerificationCode;

        var challenge = await _twoFactor.VerifyAsync(user, request.ChallengeToken, request.Code, cancellationToken);
        if (challenge.IsError)
            return challenge.Errors;

        var session = await _sessionService.CreateSessionAsync(user.UserId, challenge.Value, cancellationToken);
        var accessTtl = await _sessionService.GetAccessTokenLifetimeSecondsAsync(cancellationToken);
        var accessToken = _jwtTokenService.GenerateAccessToken(user, TimeSpan.FromSeconds(accessTtl));

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return new AuthResultDto
        {
            AccessToken = accessToken,
            RefreshToken = session.Token,
            ExpiresAt = DateTime.UtcNow.AddSeconds(accessTtl),
            RefreshTokenExpiresAt = session.ExpiresAt,
            User = UserProfileDto.FromUser(user)
        };
    }
}
