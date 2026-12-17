using Microsoft.Extensions.Caching.Memory;

namespace Smakosz.API.Services;

public sealed class VerificationResendCooldown : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly MemoryCache _recent = new(new MemoryCacheOptions { SizeLimit = 4096 });
    private readonly object _gate = new();

    public bool TryAcquire(string email)
    {
        lock (_gate)
        {
            if (_recent.TryGetValue(email, out _))
                return false;

            _recent.Set(email, true, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = Interval,
                Size = 1
            });
            return _recent.TryGetValue(email, out _);
        }
    }

    public void Dispose() => _recent.Dispose();
}
