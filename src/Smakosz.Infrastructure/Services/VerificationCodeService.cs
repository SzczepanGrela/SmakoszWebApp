using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities;
using Smakosz.Domain.Enums;

namespace Smakosz.Infrastructure.Services;

public class VerificationCodeService : IVerificationCodeService
{
    private readonly ISmakoszDbContext _db;
    private readonly ICodeHasher _codeHasher;

    public VerificationCodeService(ISmakoszDbContext db, ICodeHasher codeHasher)
    {
        _db = db;
        _codeHasher = codeHasher;
    }

    public async Task<string> CreateCodeAsync(int userId, VerificationCodeType type, CancellationToken ct)
    {
        var ttlMinutes = await GetTtlMinutesAsync(ct);
        return await CreateCodeInternalAsync(userId, type, TimeSpan.FromMinutes(ttlMinutes), payload: null, ct);
    }

    public async Task<string> CreateCodeAsync(int userId, VerificationCodeType type, TimeSpan ttl, CancellationToken ct)
        => await CreateCodeInternalAsync(userId, type, ttl, payload: null, ct);

    public async Task<string> CreateCodeAsync(int userId, VerificationCodeType type, string? payload, CancellationToken ct)
    {
        var ttlMinutes = await GetTtlMinutesAsync(ct);
        return await CreateCodeInternalAsync(userId, type, TimeSpan.FromMinutes(ttlMinutes), payload, ct);
    }

    public async Task<bool> TryReserveAttemptAsync(int verificationCodeId, int maxAttempts, CancellationToken ct)
    {
        var updated = await _db.VerificationCodes
            .Where(x => x.VerificationCodeId == verificationCodeId
                && x.ExpiresAt > DateTime.UtcNow && x.AttemptsCount < maxAttempts)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.AttemptsCount, x => x.AttemptsCount + 1), ct);
        return updated == 1;
    }

    private async Task<string> CreateCodeInternalAsync(int userId, VerificationCodeType type, TimeSpan ttl, string? payload, CancellationToken ct)
    {
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

        _db.VerificationCodes.Add(new VerificationCode
        {
            UserId = userId,
            CodeHash = _codeHasher.Hash(code),
            Type = type,
            Payload = payload,
            ExpiresAt = DateTime.UtcNow.Add(ttl)
        });

        await _db.SaveChangesAsync(ct);
        return code;
    }

    private async Task<int> GetTtlMinutesAsync(CancellationToken ct)
    {
        var config = await _db.SystemConfigs
            .FirstOrDefaultAsync(c => c.Key == "auth.verify_code_ttl_min", ct);

        if (config is not null && int.TryParse(config.Value, out var value) && value > 0)
            return value;

        return 15;
    }
}
