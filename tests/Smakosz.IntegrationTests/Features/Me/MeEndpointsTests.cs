using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities;
using Smakosz.Domain.Enums;
using Smakosz.Infrastructure.Services;
using Smakosz.IntegrationTests.Infrastructure;

namespace Smakosz.IntegrationTests.Features.Me;

public class MeEndpointsTests : IntegrationTestBase
{
    private const string DemoOrigin = "https://smakosz.grela.dev";

    protected override async Task SeedAsync()
    {
        var hasher = Factory.GetService<IPasswordHasher>();
        var hash = hasher.Hash(SeedHelpers.DefaultPassword);

        await Factory.SeedDataAsync(async db =>
        {
            var city = SeedHelpers.CreateCity(1, "Warszawa");
            var user1 = SeedHelpers.CreateUser(1, "jan-kowalski", "jan@smakosz.test", hash);
            var user2 = SeedHelpers.CreateUser(2, "anna-nowak", "anna@smakosz.test", hash);
            var restaurant = SeedHelpers.CreateRestaurant(1, "Pizzeria Roma", city.CityId);
            var dish = SeedHelpers.CreateDish(1, "Pizza Margherita", restaurant.RestaurantId, 24.90m);

            db.Cities.Add(city);
            db.Users.AddRange(user1, user2);
            db.Restaurants.Add(restaurant);
            db.Dishes.Add(dish);
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task GetProfile_Returns200()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        var response = await client.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetProfile_Unauthorized_Returns401()
    {
        var response = await AnonymousClient.GetAsync("/api/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SaveDish_Returns204()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        var response = await client.PostAsync("/api/me/saved-dishes/pizza-margherita", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SaveDish_Already_Returns409()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        await client.PostAsync("/api/me/saved-dishes/pizza-margherita", null);

        var response = await client.PostAsync("/api/me/saved-dishes/pizza-margherita", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UnsaveDish_Returns204()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        await client.PostAsync("/api/me/saved-dishes/pizza-margherita", null);

        var response = await client.DeleteAsync("/api/me/saved-dishes/pizza-margherita");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task FollowUser_Returns204()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        var response = await client.PostAsync("/api/me/following/anna-nowak", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task FollowSelf_Returns422()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        var response = await client.PostAsync("/api/me/following/jan-kowalski", null);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task FavoriteRestaurant_Returns204()
    {
        using var client = Factory.CreateUserClient(1, "jan-kowalski");

        var response = await client.PostAsync("/api/me/favorite-restaurants/pizzeria-roma", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task PublicDemo_AllowsOwnProfileAndLists()
    {
        using var host = CreatePublicDemoHost();
        using var member = CreatePublicDemoClient(host, userId: 1);
        using var otherMember = CreatePublicDemoClient(host, userId: 2);

        using var profile = await member.PutAsJsonAsync("/api/me", new
        {
            Username = "jan-demo",
            Bio = "Ignored in the demo",
            AvatarUrl = "https://example.test/avatar.jpg"
        });
        profile.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await Factory.SeedDataAsync(async db =>
        {
            var user = (await db.Users.FindAsync(1))!;
            user.Username.Should().Be("jan-demo");
            user.AvatarUrl.Should().BeNull();
        });

        foreach (var path in new[]
        {
            "/api/me/saved-dishes/pizza-margherita",
            "/api/me/favorite-restaurants/pizzeria-roma"
        })
        {
            using var add = await member.PostAsync(path, null);
            add.StatusCode.Should().Be(HttpStatusCode.NoContent);

            using var removeAsOtherUser = await otherMember.DeleteAsync(path);
            removeAsOtherUser.StatusCode.Should().Be(HttpStatusCode.NotFound);

            using var remove = await member.DeleteAsync(path);
            remove.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task PublicDemo_EnforcesOriginAuthenticationAndWriteScope()
    {
        using var host = CreatePublicDemoHost();
        using var member = CreatePublicDemoClient(host, userId: 1);
        using var guest = CreatePublicDemoClient(host);
        using var disabledHost = CreatePublicDemoHost(accountsEnabled: false);
        using var disabledMember = CreatePublicDemoClient(disabledHost, userId: 1);
        const string saveDish = "/api/me/saved-dishes/pizza-margherita";

        using var anonymous = await guest.PostAsync(saveDish, null);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var disabled = await disabledMember.PostAsync(saveDish, null);
        disabled.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        using var unrelated = await member.PostAsync("/api/me/following/anna-nowak", null);
        unrelated.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        member.DefaultRequestHeaders.Remove("Origin");
        member.DefaultRequestHeaders.Add("Origin", "https://example.test");
        using var crossOrigin = await member.PostAsync(saveDish, null);
        crossOrigin.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PublicDemo_EnablesEmailTwoFactorAndChallengesNextLogin()
    {
        var mail = new CapturingEmailService();
        using var host = CreatePublicDemoHost(mail: mail);
        using var member = CreatePublicDemoClient(host, userId: 1);
        using var loginBrowser = CreatePublicDemoClient(host);

        using var enable = await member.PostAsync("/api/me/2fa/enable", null);
        enable.StatusCode.Should().Be(HttpStatusCode.NoContent);
        mail.LastCode.Should().NotBeNull();

        using var confirm = await member.PostAsJsonAsync("/api/me/2fa/confirm", new { Code = mail.LastCode });
        confirm.StatusCode.Should().Be(HttpStatusCode.NoContent);

        mail.LastCode = null;
        using var login = await loginBrowser.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "jan@smakosz.test",
            Password = SeedHelpers.DefaultPassword,
            TurnstileToken = "test-token"
        });
        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DeserializeError(login))!.Code.Should().Be("AUTH_2FA_REQUIRED");
        mail.LastCode.Should().NotBeNull();

        using var verified = await loginBrowser.PostAsJsonAsync("/api/auth/verify-2fa", new
        {
            Email = "jan@smakosz.test",
            Code = mail.LastCode
        });
        verified.StatusCode.Should().Be(HttpStatusCode.OK);
        verified.Headers.GetValues("Set-Cookie").Should().Contain(value => value.StartsWith("sm_rt="));
    }

    [Fact]
    public async Task PublicDemo_DisablingTwoFactorRequiresPasswordAndDedicatedCode()
    {
        await EnableTwoFactorForSeedUser();
        var mail = new CapturingEmailService();
        using var host = CreatePublicDemoHost(mail: mail);
        using var member = CreatePublicDemoClient(host, userId: 1);
        const string enrollmentCode = "346732";
        var hasher = Factory.GetService<ICodeHasher>();
        await Factory.SeedDataAsync(async db =>
        {
            db.UserNotificationSettings.Add(new() { UserId = 1, EmailSecurity = false });
            db.VerificationCodes.Add(new VerificationCode
            {
                UserId = 1,
                Type = VerificationCodeType.TwoFactorAuth,
                CodeHash = hasher.Hash(enrollmentCode),
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
            await db.SaveChangesAsync();
        });

        using var otherPurpose = await DisableAsync(member, enrollmentCode);
        (await DeserializeError(otherPurpose))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");

        using var passwordOnly = await member.PostAsJsonAsync("/api/me/2fa/disable", new { Password = SeedHelpers.DefaultPassword });
        passwordOnly.IsSuccessStatusCode.Should().BeFalse();
        mail.DisableCode.Should().BeNull();

        using var wrongPassword = await RequestDisableAsync(member, "invalid password");
        wrongPassword.IsSuccessStatusCode.Should().BeFalse();
        mail.DisableCode.Should().BeNull();
        using var requested = await RequestDisableAsync(member);
        requested.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var code = mail.DisableCode;
        code.Should().NotBeNull();

        using var repeatedRequest = await RequestDisableAsync(member);
        (await DeserializeError(repeatedRequest))!.Code.Should().Be("AUTH_2FA_DISABLE_CODE_LIMITED");
        mail.DisableCode.Should().Be(code);

        using var invalid = await DisableAsync(member, code == "123456" ? "654321" : "123456");
        (await DeserializeError(invalid))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");

        var submissions = await Task.WhenAll(DisableAsync(member, code!), DisableAsync(member, code!));
        try
        {
            submissions.Should().ContainSingle(response => response.StatusCode == HttpStatusCode.NoContent);
        }
        finally
        {
            foreach (var response in submissions)
                response.Dispose();
        }

        await Factory.SeedDataAsync(async db =>
        {
            var user = (await db.Users.FindAsync(1))!;
            user.Is2faEnabled.Should().BeFalse();
            (await db.VerificationCodes.AnyAsync(code => code.UserId == 1 && code.Type == VerificationCodeType.TwoFactorDisable))
                .Should().BeFalse();
            (await db.SecurityLogs.CountAsync(log => log.UserId == 1 && log.EventType == SecurityEventType.TwoFactorDisabled))
                .Should().Be(1);
            (await db.Notifications.CountAsync(notification => notification.UserId == 1 && notification.SendEmail
                && notification.GroupKey!.StartsWith("security:two_factor_disabled:1:"))).Should().Be(1);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicDemo_DisableCodeRejectsExpiryAndExhaustedAttempts(bool expire)
    {
        await EnableTwoFactorForSeedUser();
        var mail = new CapturingEmailService();
        using var host = CreatePublicDemoHost(mail: mail);
        using var member = CreatePublicDemoClient(host, userId: 1);
        using var requested = await RequestDisableAsync(member);
        requested.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var code = mail.DisableCode!;

        if (expire)
        {
            await Factory.SeedDataAsync(async db =>
            {
                var challenge = await db.VerificationCodes.SingleAsync(code => code.Type == VerificationCodeType.TwoFactorDisable);
                challenge.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            });
        }
        else
        {
            var wrongCode = code == "123456" ? "654321" : "123456";
            var invalidAttempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => DisableAsync(member, wrongCode)));
            foreach (var attempt in invalidAttempts)
            {
                using (attempt)
                    (await DeserializeError(attempt))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
            }
        }

        using var denied = await DisableAsync(member, code);
        (await DeserializeError(denied))!.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
        await Factory.SeedDataAsync(async db =>
        {
            var user = (await db.Users.FindAsync(1))!;
            user.Is2faEnabled.Should().BeTrue();
        });
    }

    private Task EnableTwoFactorForSeedUser() => Factory.SeedDataAsync(async db =>
    {
        var user = (await db.Users.FindAsync(1))!;
        user.Is2faEnabled = true;
        await db.SaveChangesAsync();
    });

    private static Task<HttpResponseMessage> RequestDisableAsync(HttpClient client, string password = SeedHelpers.DefaultPassword)
        => client.PostAsJsonAsync("/api/me/2fa/disable/request", new { Password = password });

    private static Task<HttpResponseMessage> DisableAsync(HttpClient client, string code)
        => client.PostAsJsonAsync("/api/me/2fa/disable", new { Password = SeedHelpers.DefaultPassword, Code = code });

    private WebApplicationFactory<Program> CreatePublicDemoHost(bool accountsEnabled = true, CapturingEmailService? mail = null)
        => Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Features:ReadOnlyHost"] = new Uri(DemoOrigin).Host,
                ["Features:PublicAccountsEnabled"] = accountsEnabled.ToString(),
                ["Turnstile:PublicSiteKey"] = "local-demo-site-key",
                ["Turnstile:PublicSecretKey"] = "local-demo-secret-key"
            }));

            if (mail is not null)
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IEmailService>();
                    services.AddSingleton<IEmailService>(mail);
                });
        });

    private static HttpClient CreatePublicDemoClient(WebApplicationFactory<Program> host, int? userId = null)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(DemoOrigin) });
        client.DefaultRequestHeaders.Add("Origin", DemoOrigin);
        if (userId.HasValue)
        {
            var token = TestAuthHelper.GenerateJwtToken(userId.Value, $"user-{userId}", $"user-{userId}@smakosz.test", "User");
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }
        return client;
    }

    private sealed class CapturingEmailService : StubEmailService
    {
        public string? LastCode { get; set; }
        public string? DisableCode { get; private set; }

        public override Task SendTwoFactorDisableCodeAsync(string email, string code, CancellationToken ct = default)
        {
            DisableCode = code;
            return Task.CompletedTask;
        }

        public override Task Send2faCodeAsync(string email, string code, CancellationToken ct = default)
        {
            LastCode = code;
            return Task.CompletedTask;
        }
    }
}
