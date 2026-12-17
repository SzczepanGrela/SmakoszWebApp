using Smakosz.Infrastructure.Configuration;

namespace Smakosz.API.Middleware;

public sealed class PublicDemoAccessMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private static readonly HashSet<string> AccountWrites = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/auth/register",
        "/api/auth/login",
        "/api/auth/verify-email",
        "/api/auth/resend-verification",
        "/api/auth/forgot-password",
        "/api/auth/reset-password",
        "/api/auth/verify-2fa",
        "/api/auth/resend-2fa",
        "/api/auth/refresh",
        "/api/auth/logout"
    };

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!PublicAccounts.IsPublicHost(configuration, request.Host.Host)
            || !request.Path.StartsWithSegments("/api")
            || HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            || HttpMethods.IsOptions(request.Method))
        {
            await next(context);
            return;
        }

        if (!PublicAccounts.IsEnabled(configuration) || !HttpMethods.IsPost(request.Method)
            || !AccountWrites.Contains(request.Path.Value ?? string.Empty))
        {
            await RejectAsync(context, StatusCodes.Status503ServiceUnavailable, "DEMO_READ_ONLY",
                "Ta operacja jest niedostępna w publicznym katalogu.");
            return;
        }

        var expectedOrigin = $"https://{configuration["Features:ReadOnlyHost"]}";
        if (!request.IsHttps || !string.Equals(request.Headers.Origin.ToString(), expectedOrigin, StringComparison.OrdinalIgnoreCase))
        {
            await RejectAsync(context, StatusCodes.Status403Forbidden, "INVALID_ORIGIN",
                "Żądanie musi pochodzić ze strony Smakosza.");
            return;
        }

        await next(context);
    }

    private static async Task RejectAsync(HttpContext context, int status, string code, string message)
    {
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { success = false, error = new { code, message } });
    }
}
