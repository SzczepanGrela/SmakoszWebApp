using System.Net;
using System.Text.Json;
using Smakosz.Client.Auth;
using Smakosz.Client.Pages.Auth;
using Smakosz.ClientTests.Common;

namespace Smakosz.ClientTests.Pages;

public class PasswordResetTests : BunitTestBase
{
    [Fact]
    public void ResetPassword_SubmitsTheEmailCodeToTheApi()
    {
        using var handler = new ResetRequestHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") };
        var authService = new AuthService(new SmakoszApiClient(client),
            new CookieAuthStateProvider(Substitute.For<IHttpClientFactory>()));
        Services.AddSingleton<IAuthService>(authService);

        var page = RenderComponent<ResetPassword>();
        page.Find("#reset-email").Change("reader@example.test");
        page.Find("#reset-code").Change("123456");
        foreach (var passwordInput in page.FindAll("input[type='password']"))
            passwordInput.Input("TestPassword123!");
        page.Find("button.btn-primary").Click();

        page.WaitForAssertion(() => page.Find(".alert-success").TextContent.Should().Contain("Hasło zostało zmienione"));
        handler.Path.Should().Be("/api/auth/reset-password");
        using var payload = JsonDocument.Parse(handler.Body!);
        var fields = payload.RootElement;
        fields.GetProperty("Email").GetString().Should().Be("reader@example.test");
        fields.GetProperty("Code").GetString().Should().Be("123456");
        fields.GetProperty("NewPassword").GetString().Should().Be("TestPassword123!");
    }

    private sealed class ResetRequestHandler : HttpMessageHandler
    {
        public string? Path { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }
}
