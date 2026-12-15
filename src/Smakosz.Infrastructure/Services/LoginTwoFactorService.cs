using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities;
using Smakosz.Domain.Entities.System;
using Smakosz.Domain.Enums;

namespace Smakosz.Infrastructure.Services;

public sealed class LoginTwoFactorService(
    ISmakoszDbContext db,
    IEmailService email,
    ICodeHasher hasher,
    IValidationConfigProvider config,
    IDateTimeProvider clock) : ILoginTwoFactorService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);
    private const int ResendLimit = 3;

    public async Task<PendingLoginChallenge> StartAsync(User user, bool rememberMe, CancellationToken ct)
    {
        var token = RandomNumberGenerator.GetHexString(64, lowercase: true);
        var now = clock.UtcNow;
        var expiresAt = now.Add(Lifetime);
        db.VerificationCodes.Add(new VerificationCode
        {
            UserId = user.UserId,
            Type = VerificationCodeType.LoginTwoFactor,
            // Login challenges use the indexed column for the browser-token binding.
            CodeHash = HashBinding(user, token),
            Payload = JsonSerializer.Serialize(new DeliveryState(rememberMe, now, 0)),
            CreatedAt = now,
            ExpiresAt = expiresAt
        });
        await db.SaveChangesAsync(ct);
        await SendAsync(user.Email, token, ct);
        return new PendingLoginChallenge(token, expiresAt);
    }

    public async Task<ErrorOr<bool>> VerifyAsync(User user, string? token, string code, CancellationToken ct)
    {
        if (token is not { Length: 64 })
            return DomainErrors.Auth.InvalidVerificationCode;

        var challenge = FindActive(user, token, clock.UtcNow);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(GetCode(token))))
        {
            await challenge.ExecuteUpdateAsync(
                update => update.SetProperty(row => row.AttemptsCount, row => row.AttemptsCount + 1), ct);
            return DomainErrors.Auth.InvalidVerificationCode;
        }

        var pending = await challenge.AsNoTracking().SingleOrDefaultAsync(ct);
        if (pending?.Payload is null)
            return DomainErrors.Auth.InvalidVerificationCode;

        var state = JsonSerializer.Deserialize<DeliveryState>(pending.Payload)!;
        var consumed = await challenge.Where(row => row.VerificationCodeId == pending.VerificationCodeId)
            .ExecuteDeleteAsync(ct);
        if (consumed != 1)
            return DomainErrors.Auth.InvalidVerificationCode;

        return state.RememberMe;
    }

    public async Task<ErrorOr<Success>> ResendAsync(User user, string? token, CancellationToken ct)
    {
        if (token is not { Length: 64 })
            return DomainErrors.Auth.InvalidVerificationCode;

        var now = clock.UtcNow;
        var challenge = FindActive(user, token, now);
        var pending = await challenge.AsNoTracking().SingleOrDefaultAsync(ct);
        if (pending?.Payload is null)
            return DomainErrors.Auth.InvalidVerificationCode;

        var state = JsonSerializer.Deserialize<DeliveryState>(pending.Payload)!;
        if (state.ResendCount >= ResendLimit || state.LastSentAt.Add(ResendCooldown) > now)
            return DomainErrors.Auth.TwoFactorResendLimited;

        var next = JsonSerializer.Serialize(state with { LastSentAt = now, ResendCount = state.ResendCount + 1 });
        var reserved = await challenge
            .Where(row => row.VerificationCodeId == pending.VerificationCodeId && row.Payload == pending.Payload)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Payload, next), ct);
        if (reserved != 1)
            return DomainErrors.Auth.TwoFactorResendLimited;

        // A resend sends the same code and leaves both its expiry and the verification budget in place.
        await SendAsync(user.Email, token, ct);
        return Result.Success;
    }

    private IQueryable<VerificationCode> FindActive(User user, string token, DateTime now)
    {
        var limit = config.GetInt("auth.verify_code_max_attempts", 3);
        if (limit <= 0)
            limit = 3;

        var binding = HashBinding(user, token);
        return db.VerificationCodes.Where(row =>
            row.UserId == user.UserId
            && row.Type == VerificationCodeType.LoginTwoFactor
            && row.CodeHash == binding
            && row.ExpiresAt > now
            && row.AttemptsCount < limit
            && row.User.PasswordHash == user.PasswordHash
            && row.User.Email == user.Email
            && row.User.EmailVerified
            && row.User.IsActive
            && !row.User.IsBanned
            && row.User.Is2faEnabled);
    }

    private string HashBinding(User user, string token) =>
        hasher.Hash($"login-2fa/binding:{token}:{user.Email}:{user.PasswordHash}");

    private string GetCode(string token)
    {
        var hash = hasher.Hash($"login-2fa/code:{token}");
        var value = ulong.Parse(hash.AsSpan(0, 12), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (value % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private async Task SendAsync(string address, string token, CancellationToken ct)
    {
        await email.Send2faCodeAsync(address, GetCode(token), ct);
        var now = clock.UtcNow;
        db.EmailLogs.Add(new EmailLog
        {
            Type = "TwoFactorAuth",
            Recipient = address,
            Subject = "Kod 2FA",
            Status = "sent",
            CreatedAt = now,
            SentAt = now
        });
        await db.SaveChangesAsync(ct);
    }

    private sealed record DeliveryState(bool RememberMe, DateTime LastSentAt, int ResendCount);
}
