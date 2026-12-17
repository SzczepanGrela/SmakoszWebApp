using Microsoft.Extensions.Options;
using Smakosz.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Smakosz.Application.Common.Interfaces;

namespace Smakosz.API.Controllers;

[Route("api/config")]
[ApiController]
public class ConfigController : ControllerBase
{
    private readonly IPublicConfigProvider _configProvider;
    private readonly IOptions<MlFeatureOptions> _mlFeatures;
    private readonly IConfiguration _configuration;

    public ConfigController(
        IPublicConfigProvider configProvider,
        IOptions<MlFeatureOptions> mlFeatures,
        IConfiguration configuration)
    {
        _configProvider = configProvider;
        _mlFeatures = mlFeatures;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpGet("public")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetPublicConfig(CancellationToken ct)
    {
        var config = await _configProvider.GetPublicConfigAsync(ct);
        var readOnly = PublicAccounts.IsPublicHost(_configuration, Request.Host.Host);
        var publicAccounts = readOnly && PublicAccounts.IsEnabled(_configuration);
        return Ok(new Dictionary<string, string>(config)
        {
            [MlFeatureOptions.PublicConfigKey] = _mlFeatures.Value.MlEnabled ? "true" : "false",
            ["features.read_only"] = readOnly ? "true" : "false",
            ["features.public_accounts_enabled"] = publicAccounts ? "true" : "false",
            ["turnstile.public_site_key"] = publicAccounts ? _configuration["Turnstile:PublicSiteKey"]! : string.Empty
        });
    }
}
