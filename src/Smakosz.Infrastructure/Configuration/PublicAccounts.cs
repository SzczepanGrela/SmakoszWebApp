using Microsoft.Extensions.Configuration;

namespace Smakosz.Infrastructure.Configuration;

public static class PublicAccounts
{
    public static bool IsPublicHost(IConfiguration configuration, string? host) =>
        !string.IsNullOrEmpty(host)
        && string.Equals(host, configuration["Features:ReadOnlyHost"], StringComparison.OrdinalIgnoreCase);

    public static bool IsEnabled(IConfiguration configuration) =>
        configuration.GetValue<bool>("Features:PublicAccountsEnabled")
        && IsProductionKey(configuration["Turnstile:PublicSiteKey"])
        && IsProductionKey(configuration["Turnstile:PublicSecretKey"]);

    private static bool IsProductionKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && !key.StartsWith("1x000000") && !key.StartsWith("2x000000")
        && !key.StartsWith("3x000000");
}
