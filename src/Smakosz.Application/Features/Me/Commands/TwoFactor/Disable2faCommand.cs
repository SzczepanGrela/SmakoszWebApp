using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities.System;
using Smakosz.Domain.Enums;

namespace Smakosz.Application.Features.Me.Commands.TwoFactor;

public record Disable2faCommand(string Password, string Code) : IRequest<ErrorOr<Success>>;

public class Disable2faHandler : IRequestHandler<Disable2faCommand, ErrorOr<Success>>
{
    private readonly ISmakoszDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISecurityNotificationService _securityNotifications;
    private readonly IVerificationCodeService _verificationCodes;
    private readonly ICodeHasher _codeHasher;

    public Disable2faHandler(
        ISmakoszDbContext db,
        ICurrentUserService currentUser,
        IPasswordHasher passwordHasher,
        ISecurityNotificationService securityNotifications,
        IVerificationCodeService verificationCodes,
        ICodeHasher codeHasher)
    {
        _db = db;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _securityNotifications = securityNotifications;
        _verificationCodes = verificationCodes;
        _codeHasher = codeHasher;
    }

    public async Task<ErrorOr<Success>> Handle(Disable2faCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
            return DomainErrors.Auth.InvalidCredentials;

        var userId = _currentUser.UserId.Value;

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId && !u.IsDeleted, cancellationToken);

        if (user is null)
            return DomainErrors.User.NotFound;

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
            return DomainErrors.Auth.InvalidCredentials;

        if (!user.Is2faEnabled)
            return DomainErrors.Auth.TwoFactorNotEnabled;

        var pendingCodes = await _db.VerificationCodes
            .Where(vc => vc.UserId == userId
                && (vc.Type == VerificationCodeType.TwoFactorDisable || vc.Type == VerificationCodeType.TwoFactorAuth))
            .OrderByDescending(vc => vc.VerificationCodeId)
            .ToListAsync(cancellationToken);
        var challenge = pendingCodes.FirstOrDefault(vc => vc.Type == VerificationCodeType.TwoFactorDisable);
        if (challenge is null || string.IsNullOrEmpty(request.Code)
            || !await _verificationCodes.TryReserveAttemptAsync(challenge.VerificationCodeId, 3, cancellationToken)
            || !_codeHasher.Verify(request.Code, challenge.CodeHash))
            return DomainErrors.Auth.InvalidVerificationCode;

        user.Is2faEnabled = false;
        _db.VerificationCodes.RemoveRange(pendingCodes);

        _db.SecurityLogs.Add(new SecurityLog
        {
            EventType = SecurityEventType.TwoFactorDisabled,
            IpAddress = _currentUser.IpAddress,
            UserAgent = _currentUser.UserAgent,
            CountryCode = _currentUser.CountryCode,
            Email = user.Email,
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        await _securityNotifications.NotifyTwoFactorDisabledAsync(userId, _currentUser.IpAddress, _currentUser.CountryCode, _currentUser.UserAgent, cancellationToken);

        return Result.Success;
    }
}
