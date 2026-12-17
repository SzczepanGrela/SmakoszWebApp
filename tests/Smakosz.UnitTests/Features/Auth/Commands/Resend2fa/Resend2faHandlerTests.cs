using ErrorOr;
using FluentAssertions;
using NSubstitute;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Auth.Commands.Resend2fa;
using Smakosz.UnitTests.Common.TestInfrastructure;
using Smakosz.UnitTests.Common.TestInfrastructure.EntityBuilders;

namespace Smakosz.UnitTests.Features.Auth.Commands.Resend2fa;

[Trait("Category", "Handlers")]
public class Resend2faHandlerTests
{
    [Fact]
    public async Task Handle_KnownUser_UsesBrowserChallenge()
    {
        var (db, sets) = DbContextMockFactory.Create();
        var user = new UserBuilder().WithEmail("user@example.com").With2faEnabled().Build();
        sets.Users.Add(user);
        DbContextMockFactory.Refresh(db, sets);
        var twoFactor = Substitute.For<ILoginTwoFactorService>();
        twoFactor.ResendAsync(user, "browser-token", CancellationToken.None)
            .Returns(Task.FromResult<ErrorOr<Success>>(Result.Success));

        var result = await new Resend2faHandler(db, twoFactor).Handle(
            new Resend2faCommand(user.Email) { ChallengeToken = "browser-token" }, CancellationToken.None);

        result.IsError.Should().BeFalse();
        await twoFactor.Received(1).ResendAsync(user, "browser-token", CancellationToken.None);
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsInvalidCode()
    {
        var (db, _) = DbContextMockFactory.Create();
        var twoFactor = Substitute.For<ILoginTwoFactorService>();

        var result = await new Resend2faHandler(db, twoFactor).Handle(
            new Resend2faCommand("unknown@example.com"), CancellationToken.None);

        result.FirstError.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
        twoFactor.ReceivedCalls().Should().BeEmpty();
    }
}
