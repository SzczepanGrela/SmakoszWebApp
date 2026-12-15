using ErrorOr;
using NSubstitute;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Smakosz.API.Controllers;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Recommendations.Queries.GetRecommendations;
using Smakosz.Infrastructure.Configuration;

namespace Smakosz.UnitTests.API.Controllers;

public class MlFeatureTests
{
    [Fact]
    public async Task DisabledRecommendations_DoNotInvokeTheRecommendationHandler()
    {
        var mediator = Substitute.For<IMediator>();
        var controller = new RecommendationsController(mediator, Options.Create(new MlFeatureOptions { MlEnabled = false }));

        var response = await controller.GetRecommendations();

        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ObjectResult>(response).StatusCode);
        await mediator.DidNotReceive().Send(Arg.Any<GetRecommendationsQuery>());
    }

    [Fact]
    public async Task EnabledRecommendations_InvokeTheRecommendationHandler()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<GetRecommendationsQuery>())
            .Returns((ErrorOr<RecommendationsDto>)new RecommendationsDto());
        var controller = new RecommendationsController(mediator, Options.Create(new MlFeatureOptions()));

        Assert.IsType<OkObjectResult>(await controller.GetRecommendations());

        await mediator.Received(1).Send(Arg.Any<GetRecommendationsQuery>());
    }

    [Fact]
    public async Task PortfolioConfig_ReportsMlDisabledWithoutChangingTheCachedConfiguration()
    {
        var provider = Substitute.For<IPublicConfigProvider>();
        var cached = new Dictionary<string, string> { [MlFeatureOptions.PublicConfigKey] = "true" };
        provider.GetPublicConfigAsync(CancellationToken.None).Returns(cached);
        var controller = new ConfigController(provider, Options.Create(new MlFeatureOptions { MlEnabled = false }));

        var result = Assert.IsType<OkObjectResult>(await controller.GetPublicConfig(CancellationToken.None));
        var config = Assert.IsType<Dictionary<string, string>>(result.Value);

        Assert.Equal("false", config[MlFeatureOptions.PublicConfigKey]);
        Assert.Equal("true", cached[MlFeatureOptions.PublicConfigKey]);
    }
}
