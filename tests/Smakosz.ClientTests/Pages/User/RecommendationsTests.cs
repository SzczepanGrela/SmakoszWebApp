using Smakosz.Client.Pages.User;
using Smakosz.ClientTests.Common;

namespace Smakosz.ClientTests.Pages.User;

public class RecommendationsTests : BunitTestBase
{
    [Fact]
    public async Task DisabledMl_OffersSearchWithoutRequestingRecommendations()
    {
        SetAuthenticatedUser();
        var service = Services.GetRequiredService<IRecommendationService>();
        var cut = RenderComponent<Recommendations>(parameters => parameters.AddCascadingValue("MlEnabled", false));

        cut.Markup.Should().Contain("Spersonalizowane rekomendacje są obecnie niedostępne.");
        cut.Find("a").GetAttribute("href").Should().Be("/search");
        await service.DidNotReceive().GetRecommendationsAsync();
    }
}
