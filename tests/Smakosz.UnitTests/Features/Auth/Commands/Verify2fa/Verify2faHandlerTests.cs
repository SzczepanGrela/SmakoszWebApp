using ErrorOr;
using FluentAssertions;
using NSubstitute;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Auth.Commands.Verify2fa;
using Smakosz.UnitTests.Common.TestInfrastructure;
using Smakosz.UnitTests.Common.TestInfrastructure.EntityBuilders;

namespace Smakosz.UnitTests.Features.Auth.Commands.Verify2fa;

[Trait("Category", "Handlers")]
public class Verify2faHandlerTests
{
    private readonly ISmakoszDbContext _db;
    private readonly MockDbSets _sets;
    private readonly ILoginTwoFactorService _twoFactor = Substitute.For<ILoginTwoFactorService>();
    private readonly IJwtTokenService _jwtTokenService = Substitute.For<IJwtTokenService>();
    private readonly ISessionService _sessionService = Substitute.For<ISessionService>();

    public Verify2faHandlerTests()
    {
        (_db, _sets) = DbContextMockFactory.Create();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_VerifiedChallenge_CreatesSessionWithOriginalRememberMe(bool rememberMe)
    {
        var user = new UserBuilder().WithEmail("user@example.com").With2faEnabled().Build();
        _sets.Users.Add(user);
        DbContextMockFactory.Refresh(_db, _sets);
        _twoFactor.VerifyAsync(user, "browser-token", "123456", CancellationToken.None)
            .Returns(Task.FromResult<ErrorOr<bool>>(rememberMe));
        _sessionService.CreateSessionAsync(user.UserId, rememberMe, CancellationToken.None)
            .Returns(new SessionTokenResult("refresh-token", DateTime.UtcNow.AddDays(7)));

        var result = await Handler().Handle(
            new Verify2faCommand(user.Email, "123456") { ChallengeToken = "browser-token" }, CancellationToken.None);

        result.IsError.Should().BeFalse();
        result.Value.RefreshToken.Should().Be("refresh-token");
        await _sessionService.Received(1).CreateSessionAsync(user.UserId, rememberMe, CancellationToken.None);
    }

    [Fact]
    public async Task Handle_InvalidChallenge_CreatesNoSession()
    {
        var user = new UserBuilder().WithEmail("user@example.com").With2faEnabled().Build();
        _sets.Users.Add(user);
        DbContextMockFactory.Refresh(_db, _sets);
        _twoFactor.VerifyAsync(user, null, "123456", CancellationToken.None)
            .Returns(Task.FromResult<ErrorOr<bool>>(DomainErrors.Auth.InvalidVerificationCode));

        var result = await Handler().Handle(new Verify2faCommand(user.Email, "123456"), CancellationToken.None);

        result.FirstError.Code.Should().Be("AUTH_INVALID_VERIFICATION_CODE");
        _sessionService.ReceivedCalls().Should().BeEmpty();
    }

    private Verify2faHandler Handler() => new(_db, _twoFactor, _jwtTokenService, _sessionService);
}
