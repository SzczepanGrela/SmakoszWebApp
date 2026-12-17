using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities;
using Smakosz.Domain.Entities.System;
using Smakosz.Domain.Enums;

namespace Smakosz.Application.Features.Auth.Commands.ResendVerification;

public class ResendVerificationHandler : IRequestHandler<ResendVerificationCommand, ErrorOr<Success>>
{
    private readonly ISmakoszDbContext _db;
    private readonly IEmailService _emailService;
    private readonly IVerificationCodeService _verificationCodeService;

    public ResendVerificationHandler(ISmakoszDbContext db, IEmailService emailService, IVerificationCodeService verificationCodeService)
    {
        _db = db;
        _emailService = emailService;
        _verificationCodeService = verificationCodeService;
    }

    public async Task<ErrorOr<Success>> Handle(ResendVerificationCommand request, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant() && !u.IsDeleted, cancellationToken);

        if (user is null || user.EmailVerified)
            return Result.Success;

        var oldCodes = await _db.VerificationCodes
            .Where(vc => vc.UserId == user.UserId && vc.Type == VerificationCodeType.Register)
            .ToListAsync(cancellationToken);
        var code = await _verificationCodeService.CreateCodeAsync(user.UserId, VerificationCodeType.Register, cancellationToken);

        var log = new EmailLog
        {
            Type = "Verification",
            Recipient = user.Email,
            Subject = "Weryfikacja email",
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await _emailService.SendVerificationCodeAsync(user.Email, code, cancellationToken);
            _db.VerificationCodes.RemoveRange(oldCodes);
            log.Status = "sent";
            log.SentAt = DateTime.UtcNow;
        }
        catch (EmailDeliveryException exception)
        {
            log.Status = "failed";
            log.ErrorMessage = exception.Message;
        }

        _db.EmailLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
