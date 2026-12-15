using ErrorOr;
using Smakosz.Domain.Entities;

namespace Smakosz.Application.Common.Interfaces;

public interface ILoginTwoFactorService
{
    Task<PendingLoginChallenge> StartAsync(User user, bool rememberMe, CancellationToken ct);
    Task<ErrorOr<bool>> VerifyAsync(User user, string? token, string code, CancellationToken ct);
    Task<ErrorOr<Success>> ResendAsync(User user, string? token, CancellationToken ct);
}

public sealed class PendingLoginChallenge(string token, DateTime expiresAt)
{
    public string Token { get; } = token;
    public DateTime ExpiresAt { get; } = expiresAt;
}
