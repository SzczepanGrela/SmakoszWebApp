using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Smakosz.Application.Features.Auth.Dtos;

namespace Smakosz.API.Auth;

// CSRF posture: SameSite=Strict on auth cookies blocks cross-site sub-requests including form POSTs.
// No third-party OAuth providers, so the strict policy does not break any redirect callback.
// Testing env relaxes to Lax so the Playwright suite can hit the API from the client origin.
public class AuthCookieWriter
{
    private readonly IHostEnvironment _env;
    private readonly ITimeLimitedDataProtector _registrationProtector;

    public AuthCookieWriter(IHostEnvironment env, IDataProtectionProvider dataProtection)
    {
        _env = env;
        _registrationProtector = dataProtection.CreateProtector("Smakosz.Auth.Registration.v1").ToTimeLimitedDataProtector();
    }

    public void Write(HttpResponse response, string accessToken, DateTimeOffset accessExpires, string refreshToken, DateTimeOffset refreshExpires)
    {
        response.Cookies.Append(CookieNames.Access, accessToken, BuildOptions(accessExpires));
        response.Cookies.Append(CookieNames.Refresh, refreshToken, BuildOptions(refreshExpires));
    }

    public void WritePendingTwoFactor(HttpResponse response, string token, DateTimeOffset expires)
    {
        var options = BuildOptions(expires);
        options.Path = "/api/auth";
        response.Cookies.Append(CookieNames.PendingTwoFactor, token, options);
    }

    public void ClearPendingTwoFactor(HttpResponse response)
    {
        var options = BuildOptions(null);
        options.Path = "/api/auth";
        response.Cookies.Delete(CookieNames.PendingTwoFactor, options);
    }

    public void WritePendingRegistration(HttpResponse response, PendingRegistration registration)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        var options = BuildOptions(expires);
        options.Path = "/api/auth";
        var token = _registrationProtector.Protect(JsonSerializer.Serialize(registration), expires);
        response.Cookies.Append(CookieNames.PendingRegistration, token, options);
    }

    public PendingRegistration? ReadPendingRegistration(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(CookieNames.PendingRegistration, out var token))
            return null;

        try
        {
            return JsonSerializer.Deserialize<PendingRegistration>(_registrationProtector.Unprotect(token));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void ClearPendingRegistration(HttpResponse response)
    {
        var options = BuildOptions(null);
        options.Path = "/api/auth";
        response.Cookies.Delete(CookieNames.PendingRegistration, options);
    }

    public void Clear(HttpResponse response)
    {
        var deletionOptions = BuildOptions(null);
        response.Cookies.Delete(CookieNames.Access, deletionOptions);
        response.Cookies.Delete(CookieNames.Refresh, deletionOptions);
        ClearPendingTwoFactor(response);
        ClearPendingRegistration(response);
    }

    private CookieOptions BuildOptions(DateTimeOffset? expires)
    {
        var isTesting = _env.IsEnvironment("Testing");
        return new CookieOptions
        {
            HttpOnly = true,
            // Secure only in Production: WebApplicationFactory serves HTTP so a Secure cookie would never
            // ride a test request, and the local dev server also runs HTTP unless dev-certs are wired.
            Secure = _env.IsProduction(),
            SameSite = isTesting ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/",
            Expires = expires,
            IsEssential = true,
        };
    }
}
