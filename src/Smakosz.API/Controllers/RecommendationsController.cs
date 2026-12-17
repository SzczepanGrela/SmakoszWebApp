using Microsoft.Extensions.Options;
using Smakosz.Infrastructure.Configuration;
using Smakosz.Application.Features.Recommendations.Queries.GetRecommendations;

namespace Smakosz.API.Controllers;

[Route("api/recommendations")]
public class RecommendationsController : ApiController
{
    private readonly IMediator _mediator;
    private readonly IOptions<MlFeatureOptions> _mlFeatures;

    public RecommendationsController(IMediator mediator, IOptions<MlFeatureOptions> mlFeatures)
    {
        _mediator = mediator;
        _mlFeatures = mlFeatures;
    }

    [HttpGet]
    public async Task<IActionResult> GetRecommendations()
    {
        if (!_mlFeatures.Value.MlEnabled)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Spersonalizowane rekomendacje są obecnie niedostępne.");

        var result = await _mediator.Send(new GetRecommendationsQuery());
        return ToActionResult(result);
    }
}
