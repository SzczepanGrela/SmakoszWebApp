using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Helpers;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Auth.Dtos;
using Smakosz.Domain.Entities;
using Smakosz.Domain.Entities.System;
using Smakosz.Domain.Enums;

namespace Smakosz.Application.Features.Auth.Commands.VerifyEmail;

public class VerifyEmailHandler(
    ISmakoszDbContext db,
    ICodeHasher codeHasher,
    IJwtTokenService jwtTokenService,
    ISessionService sessionService,
    ICurrentUserService currentUser,
    IBusinessMetrics metrics) : IRequestHandler<VerifyEmailCommand, ErrorOr<AuthResultDto?>>
{
    public async Task<ErrorOr<AuthResultDto?>> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant() && !u.IsDeleted, cancellationToken);

        if (user is null)
            return DomainErrors.Auth.InvalidVerificationCode;

        if (user.EmailVerified)
            return (AuthResultDto?)null;

        var now = DateTime.UtcNow;
        var verificationCodes = await db.VerificationCodes
            .Where(vc => vc.UserId == user.UserId
                && vc.Type == VerificationCodeType.Register
                && vc.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        var maxAttempts = await GetMaxAttemptsAsync(cancellationToken);

        var verificationCode = verificationCodes
            .FirstOrDefault(vc => vc.AttemptsCount < maxAttempts && codeHasher.Verify(request.Code, vc.CodeHash));

        if (verificationCode is null)
        {
            foreach (var vc in verificationCodes)
            {
                vc.AttemptsCount++;
            }
            await db.SaveChangesAsync(cancellationToken);
            return DomainErrors.Auth.InvalidVerificationCode;
        }

        user.EmailVerified = true;
        db.VerificationCodes.RemoveRange(verificationCodes);

        AuthResultDto? session = null;
        if (request.Registration == new PendingRegistration(user.UserId, user.SecurityStamp)
            && user.Role == UserRole.User && user.IsActive && !user.IsBanned && !user.Is2faEnabled
            && (user.LockedUntilUtc is null || user.LockedUntilUtc <= now))
        {
            var ipAddress = currentUser.IpAddress;
            var hasBannedIdentifier = await db.BannedIdentifiers.AnyAsync(b =>
                (b.ExpiresAt == null || b.ExpiresAt > now) &&
                ((b.Type == BannedIdentifierType.Email && b.Value == user.Email) ||
                 (b.Type == BannedIdentifierType.Ip && ipAddress != null && b.Value == ipAddress)),
                cancellationToken);

            if (!hasBannedIdentifier)
                session = await CreateSessionAsync(user, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (session is not null)
            metrics.RecordLogin("success");

        return session;
    }

    private async Task<int> GetMaxAttemptsAsync(CancellationToken ct)
    {
        var config = await db.SystemConfigs
            .FirstOrDefaultAsync(c => c.Key == "auth.verify_code_max_attempts", ct);
        return config is not null && int.TryParse(config.Value, out var v) && v > 0 ? v : 3;
    }

    private async Task<AuthResultDto> CreateSessionAsync(User user, DateTime now, CancellationToken ct)
    {
        var session = await sessionService.CreateSessionAsync(user.UserId, rememberMe: false, ct);
        var accessTtl = TimeSpan.FromSeconds(await sessionService.GetAccessTokenLifetimeSecondsAsync(ct));
        var accessToken = jwtTokenService.GenerateAccessToken(user, accessTtl);
        user.LastLoginAt = now;
        user.FailedLoginCount = 0;
        user.LockedUntilUtc = null;
        db.SecurityLogs.Add(new SecurityLog
        {
            EventType = SecurityEventType.SuccessfulLogin,
            UserId = user.UserId,
            Email = user.Email,
            IpAddress = currentUser.IpAddress,
            UserAgent = currentUser.UserAgent,
            CountryCode = currentUser.CountryCode,
            Details = SecurityLogDetails.LoginSuccess(),
            CreatedAt = now
        });

        return new AuthResultDto
        {
            AccessToken = accessToken,
            RefreshToken = session.Token,
            ExpiresAt = DateTime.UtcNow.Add(accessTtl),
            RefreshTokenExpiresAt = session.ExpiresAt,
            User = UserProfileDto.FromUser(user)
        };
    }
}
