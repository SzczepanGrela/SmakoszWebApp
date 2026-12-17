using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Smakosz.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Smakosz.Application.Common.Interfaces;

namespace Smakosz.Infrastructure.Services;

public class TurnstileService : ITurnstileService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor? _context;
    private readonly ILogger<TurnstileService> _logger;

    public TurnstileService(HttpClient httpClient, IConfiguration configuration, ILogger<TurnstileService> logger, IHttpContextAccessor? context = null)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _context = context;
        _logger = logger;
    }

    public async Task<bool> VerifyAsync(string token, CancellationToken cancellationToken = default)
    {
        var host = _context?.HttpContext?.Request.Host.Host;
        var isPublicHost = PublicAccounts.IsPublicHost(_configuration, host);
        if (isPublicHost && !PublicAccounts.IsEnabled(_configuration))
            return false;

        var secretKey = _configuration[isPublicHost ? "Turnstile:PublicSecretKey" : "Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
            return false;

        // Private and test environments may use the Cloudflare offline test key.
        if (!isPublicHost && secretKey.StartsWith("1x000000"))
            return true;

        if (string.IsNullOrEmpty(token))
            return false;

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                new { secret = secretKey, response = token },
                cancellationToken);

            var result = await response.Content.ReadFromJsonAsync<TurnstileResponse>(cancellationToken);

            if (result?.Success != true)
            {
                _logger.LogWarning("Turnstile verification failed. Error codes: {ErrorCodes}",
                    string.Join(", ", result?.ErrorCodes ?? []));
            }

            return result?.Success == true
                && (!isPublicHost || string.Equals(result.Hostname, host, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Turnstile verification request failed");
            return false;
        }
    }

    private sealed class TurnstileResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("hostname")]
        public string? Hostname { get; set; }

        [JsonPropertyName("error-codes")]
        public string[]? ErrorCodes { get; set; }
    }
}
