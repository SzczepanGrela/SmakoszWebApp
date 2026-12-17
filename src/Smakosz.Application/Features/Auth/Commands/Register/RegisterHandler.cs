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

namespace Smakosz.Application.Features.Auth.Commands.Register;

public class RegisterHandler : IRequestHandler<RegisterCommand, ErrorOr<PendingRegistration>>
{
    private readonly ISmakoszDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IVerificationCodeService _verificationCodeService;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailService _emailService;
    private readonly IForbiddenWordService _forbiddenWords;
    private readonly ITurnstileService _turnstile;
    private readonly IBusinessMetrics _metrics;

    public RegisterHandler(ISmakoszDbContext db, IPasswordHasher passwordHasher, IVerificationCodeService verificationCodeService, ICurrentUserService currentUser, IEmailService emailService, IForbiddenWordService forbiddenWords, ITurnstileService turnstile, IBusinessMetrics metrics)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _verificationCodeService = verificationCodeService;
        _currentUser = currentUser;
        _emailService = emailService;
        _forbiddenWords = forbiddenWords;
        _turnstile = turnstile;
        _metrics = metrics;
    }

    public async Task<ErrorOr<PendingRegistration>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        if (!await _turnstile.VerifyAsync(request.TurnstileToken ?? string.Empty, cancellationToken))
        {
            _metrics.RecordRegistration("captcha_failed");
            return DomainErrors.Captcha.VerificationFailed;
        }

        var emailExists = await _db.Users
            .AnyAsync(u => u.Email == request.Email.ToLowerInvariant(), cancellationToken);

        if (emailExists)
        {
            _metrics.RecordRegistration("email_taken");
            return DomainErrors.Auth.EmailAlreadyExists;
        }

        var usernameExists = await _db.Users
            .AnyAsync(u => u.Username == request.Username, cancellationToken);

        if (usernameExists)
        {
            _metrics.RecordRegistration("username_taken");
            return DomainErrors.Auth.UsernameAlreadyExists;
        }

        if (await _forbiddenWords.ContainsAsync(request.Username, cancellationToken, ForbiddenWordCategory.Profanity, ForbiddenWordCategory.Reserved, ForbiddenWordCategory.Offensive))
        {
            _metrics.RecordRegistration("username_forbidden");
            return DomainErrors.ForbiddenWord.UsernameContainsForbiddenWord;
        }

        var emailDomain = request.Email.ToLowerInvariant().Split('@')[1];
        var ipAddress = _currentUser.IpAddress;
        var now = DateTime.UtcNow;

        var isBanned = await _db.BannedIdentifiers.AnyAsync(b =>
            (b.ExpiresAt == null || b.ExpiresAt > now) &&
            (
                (b.Type == BannedIdentifierType.Email && b.Value == request.Email.ToLowerInvariant()) ||
                (b.Type == BannedIdentifierType.EmailDomain && b.Value == emailDomain) ||
                (b.Type == BannedIdentifierType.Ip && ipAddress != null && b.Value == ipAddress)
            ), cancellationToken);

        if (isBanned)
        {
            _db.SecurityLogs.Add(new SecurityLog
            {
                EventType = SecurityEventType.BannedRegistration,
                IpAddress = ipAddress,
                UserAgent = _currentUser.UserAgent,
                CountryCode = _currentUser.CountryCode,
                Email = request.Email.ToLowerInvariant(),
                Details = SecurityLogDetails.BannedIdentifier(),
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(cancellationToken);
            _metrics.RecordRegistration("identifier_banned");
            return DomainErrors.Auth.IdentifierBanned;
        }

        var user = new User
        {
            Username = request.Username,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = UserRole.User,
            IsActive = true,
            EmailVerified = false,
            SecurityStamp = Guid.NewGuid().ToString()
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        var code = await _verificationCodeService.CreateCodeAsync(user.UserId, VerificationCodeType.Register, cancellationToken);

        await _emailService.SendVerificationCodeAsync(user.Email, code, cancellationToken);

        _db.EmailLogs.Add(new EmailLog
        {
            Type = "Verification",
            Recipient = user.Email,
            Subject = "Weryfikacja email",
            Status = "sent",
            CreatedAt = DateTime.UtcNow,
            SentAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _metrics.RecordRegistration("success");
        return new PendingRegistration(user.UserId, user.SecurityStamp);
    }
}
