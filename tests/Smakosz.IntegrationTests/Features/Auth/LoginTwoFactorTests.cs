using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Infrastructure.Services;
using Smakosz.IntegrationTests.Infrastructure;

namespace Smakosz.IntegrationTests.Features.Auth;

public class LoginTwoFactorTests : IntegrationTestBase
{
    private const string Email = "two-factor@smakosz.test";
    private readonly CapturingEmailService _mail = new();
    private readonly TestClock _clock = new();

    protected override async Task SeedAsync()
    {
        var hash = Factory.GetService<IPasswordHasher>().Hash(SeedHelpers.DefaultPassword);
        await Factory.SeedDataAsync(async db =>
        {
            var user = SeedHelpers.CreateUser(1, "two-factor", Email, hash);
            user.Is2faEnabled = true;
            db.Users.Add(user);
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task Login_RequiresBrowserChallenge_AndConsumesCodeOnce()
    {
        using var host = CreateHost();
        using var browser = host.CreateClient();
        using var otherBrowser = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var login = await LoginAsync(browser);
        login.Headers.CacheControl!.NoStore.Should().BeTrue();
        var cookies = login.Headers.GetValues("Set-Cookie").ToArray();
        cookies.Should().ContainSingle()
            .Which.Should().Contain("sm_2fa=").And.Contain("httponly").And.Contain("path=/api/auth");
        var cookie = cookies[0].Split(';')[0];
        var code = TakeSentCode();

        var withoutCookie = await otherBrowser.PostAsJsonAsync("/api/auth/verify-2fa", new
        {
            Email,
            Code = code,
            ChallengeToken = cookie["sm_2fa=".Length..]
        });
        (await DeserializeError(withoutCookie))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");

        var withoutLogin = await otherBrowser.PostAsJsonAsync("/api/auth/resend-2fa", new { Email });
        (await DeserializeError(withoutLogin))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
        _mail.Codes.Should().BeEmpty();

        var verified = await VerifyAsync(browser, code);
        verified.StatusCode.Should().Be(HttpStatusCode.OK);
        verified.Headers.GetValues("Set-Cookie").Should().Contain(value => value.StartsWith("sm_rt="));

        otherBrowser.DefaultRequestHeaders.Add("Cookie", cookie);
        var replay = await VerifyAsync(otherBrowser, code);
        (await DeserializeError(replay))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
    }

    [Fact]
    public async Task Resend_PreservesCodeExpiryAndAttemptLimit()
    {
        using var host = CreateHost();
        using var browser = host.CreateClient();
        await LoginAsync(browser);
        var originalCode = TakeSentCode();
        var wrongCode = originalCode == "000000" ? "000001" : "000000";

        var tooEarly = await browser.PostAsJsonAsync("/api/auth/resend-2fa", new { Email });
        (await DeserializeError(tooEarly))!.Code.Should().Be("AUTH_2FA_RESEND_LIMITED");

        await VerifyAsync(browser, wrongCode);
        await VerifyAsync(browser, wrongCode);

        _clock.UtcNow += TimeSpan.FromMinutes(2);
        var resent = await browser.PostAsJsonAsync("/api/auth/resend-2fa", new { Email });
        resent.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TakeSentCode().Should().Be(originalCode);

        await VerifyAsync(browser, wrongCode);
        var exhausted = await VerifyAsync(browser, originalCode);
        (await DeserializeError(exhausted))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");

        await LoginAsync(browser);
        var expiredCode = TakeSentCode();
        _clock.UtcNow += TimeSpan.FromMinutes(9);
        var beforeExpiry = await browser.PostAsJsonAsync("/api/auth/resend-2fa", new { Email });
        beforeExpiry.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TakeSentCode().Should().Be(expiredCode);

        _clock.UtcNow += TimeSpan.FromMinutes(1);
        var expired = await VerifyAsync(browser, expiredCode);
        (await DeserializeError(expired))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
    }

    private WebApplicationFactory<Program> CreateHost() => Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(_mail);
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(_clock);
        }));

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient browser)
    {
        var response = await browser.PostAsJsonAsync("/api/auth/login", new
        {
            Email,
            Password = SeedHelpers.DefaultPassword,
            TurnstileToken = "test-token"
        });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DeserializeError(response))!.Code.Should().Be("AUTH_2FA_REQUIRED");
        return response;
    }

    private static Task<HttpResponseMessage> VerifyAsync(HttpClient browser, string code)
        => browser.PostAsJsonAsync("/api/auth/verify-2fa", new { Email, Code = code });

    private string TakeSentCode()
    {
        _mail.Codes.TryDequeue(out var code).Should().BeTrue();
        return code!;
    }

    private sealed class CapturingEmailService : StubEmailService
    {
        public ConcurrentQueue<string> Codes { get; } = new();

        public override Task Send2faCodeAsync(string email, string code, CancellationToken ct = default)
        {
            Codes.Enqueue(code);
            return Task.CompletedTask;
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    }
}
