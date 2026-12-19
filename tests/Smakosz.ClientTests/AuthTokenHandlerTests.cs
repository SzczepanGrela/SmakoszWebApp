using System.Net;
using System.Net.Http.Json;
using Smakosz.Client.Auth;
using Smakosz.Client.Models;
using Smakosz.Client.Services;

namespace Smakosz.ClientTests;

public class AuthTokenHandlerTests
{
    [Theory]
    [InlineData("/api/auth/login", "AUTH_INVALID_CREDENTIALS")]
    [InlineData("/api/auth/refresh", "AUTH_INVALID_REFRESH_TOKEN")]
    public async Task PostAuthAction_Unauthorized_PreservesTheOriginalError(string path, string errorCode)
    {
        var refresh = new RecordingRefreshService();
        using var rejected = new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = JsonContent.Create(new ApiResponse<object>
            {
                Error = new ApiError { Code = errorCode, Message = "Authentication rejected" }
            })
        };
        var endpoint = new RecordingEndpoint(rejected);
        using var http = CreateClient(refresh, endpoint);
        var api = new SmakoszApiClient(http);

        var result = await api.PostApiResponseAsync<object>(path, new { turnstileToken = "one-time-test-token" });

        Assert.False(result.Success);
        Assert.Equal(errorCode, result.Error?.Code);
        Assert.Equal(0, refresh.Calls);
        Assert.Equal(1, endpoint.Calls);
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/me/settings")]
    public async Task ProtectedRequest_Unauthorized_RefreshesAndRetriesOnce(string method, string path)
    {
        var refresh = new RecordingRefreshService();
        using var rejected = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        using var accepted = new HttpResponseMessage(HttpStatusCode.OK);
        var endpoint = new RecordingEndpoint(rejected, accepted);
        using var http = CreateClient(refresh, endpoint);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await http.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, refresh.Calls);
        Assert.Equal(2, endpoint.Calls);
    }

    private static HttpClient CreateClient(RecordingRefreshService refresh, HttpMessageHandler endpoint) =>
        new(new AuthTokenHandler(refresh) { InnerHandler = endpoint }) { BaseAddress = new Uri("https://smakosz.example") };

    private sealed class RecordingRefreshService : ITokenRefreshService
    {
        public int Calls { get; private set; }

        public Task<bool> TryRefreshAsync(CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(true);
        }
    }

    private sealed class RecordingEndpoint(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responses[Calls++]);
    }
}
