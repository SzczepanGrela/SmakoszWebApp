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

    public ConfigController(IPublicConfigProvider configProvider, IOptions<MlFeatureOptions> mlFeatures)
    {
        _configProvider = configProvider;
        _mlFeatures = mlFeatures;
    }

    [AllowAnonymous]
    [HttpGet("public")]
    [ResponseCache(Duration = 300)]
    public async Task<IActionResult> GetPublicConfig(CancellationToken ct)
    {
        var config = await _configProvider.GetPublicConfigAsync(ct);
        return Ok(new Dictionary<string, string>(config)
        {
            [MlFeatureOptions.PublicConfigKey] = _mlFeatures.Value.MlEnabled ? "true" : "false"
        });
    }
}
