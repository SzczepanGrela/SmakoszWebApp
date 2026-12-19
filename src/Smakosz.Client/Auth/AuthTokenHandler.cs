using System.Net;

namespace Smakosz.Client.Auth;

// Retry a protected request once after a successful session refresh.
public class AuthTokenHandler : DelegatingHandler
{
    private readonly ITokenRefreshService _refresh;

    public AuthTokenHandler(ITokenRefreshService refresh)
    {
        _refresh = refresh;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        // Authentication actions can return 401 for submitted credentials or challenges.
        // Replaying them can consume a one-time challenge twice and mask the original error.
        var isAuthAction = request.Method == HttpMethod.Post
            && request.RequestUri?.AbsolutePath.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase) == true;
        if (response.StatusCode != HttpStatusCode.Unauthorized || isAuthAction)
            return response;

        var refreshed = await _refresh.TryRefreshAsync(cancellationToken);
        if (!refreshed)
            return response;

        response.Dispose();
        var retry = await CloneAsync(request);
        return await base.SendAsync(retry, cancellationToken);
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage source)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri);
        foreach (var header in source.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        if (source.Content is not null)
        {
            var ms = new MemoryStream();
            await source.Content.CopyToAsync(ms);
            ms.Position = 0;
            clone.Content = new StreamContent(ms);
            foreach (var header in source.Content.Headers)
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return clone;
    }
}
