using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Smakosz.API.Middleware;
using Smakosz.API.Services;

namespace Smakosz.UnitTests.API.Controllers;

public class PublicDemoAccessTests
{
    [Theory]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "https://smakosz.grela.dev", "POST", "/api/auth/register", 200)]
    [InlineData(false, "real-secret", "smakosz.grela.dev", "https", "https://smakosz.grela.dev", "POST", "/api/auth/register", 503)]
    [InlineData(true, "1x0000000000000000000000000000000AA", "smakosz.grela.dev", "https", "https://smakosz.grela.dev", "POST", "/api/auth/login", 503)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "http", "https://smakosz.grela.dev", "POST", "/api/auth/refresh", 403)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "https://other.grela.dev", "POST", "/api/auth/logout", 403)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "", "POST", "/api/auth/login", 403)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "https://smakosz.grela.dev", "POST", "/api/content/contact", 503)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "https://smakosz.grela.dev", "DELETE", "/api/auth/register", 503)]
    [InlineData(true, "real-secret", "smakosz.grela.dev", "https", "", "GET", "/api/home", 200)]
    [InlineData(false, "", "localhost", "http", "", "POST", "/api/content/contact", 200)]
    public async Task EnforcesPublicWritePolicy(
        bool enabled, string secret, string host, string scheme, string origin, string method, string path, int status)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Features:ReadOnlyHost"] = "smakosz.grela.dev",
            ["Features:PublicAccountsEnabled"] = enabled.ToString(),
            ["Turnstile:PublicSiteKey"] = "real-site-key",
            ["Turnstile:PublicSecretKey"] = secret
        }).Build();

        var context = new DefaultHttpContext();
        context.Request.Host = new HostString(host);
        context.Request.Scheme = scheme;
        context.Request.Headers.Origin = origin;
        context.Request.Method = method;
        context.Request.Path = path;
        var called = false;
        var middleware = new PublicDemoAccessMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        }, config);

        await middleware.InvokeAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(status == 200, called);
    }

    [Fact]
    public void AllowsOnlyOneVerificationResendPerAddressDuringCooldown()
    {
        using var cooldown = new VerificationResendCooldown();

        Assert.True(cooldown.TryAcquire("first@example.test"));
        Assert.False(cooldown.TryAcquire("first@example.test"));
        Assert.True(cooldown.TryAcquire("second@example.test"));
    }
}
