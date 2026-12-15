using FluentAssertions;
using NSubstitute;
using Smakosz.Application.Common.Errors;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Features.Auth.Commands.ResendVerification;
using Smakosz.UnitTests.Common.TestInfrastructure;
using Smakosz.UnitTests.Common.TestInfrastructure.EntityBuilders;

namespace Smakosz.UnitTests.Features.Auth.Commands.ResendVerification;

[Trait("Category", "Handlers")]
public class ResendVerificationHandlerTests
{
    private readonly ISmakoszDbContext _db;
    private readonly MockDbSets _sets;
    private readonly IEmailService _emailService;
    private readonly IVerificationCodeService _verificationCodeService;
    private readonly ResendVerificationHandler _handler;

    public ResendVerificationHandlerTests()
    {
        (_db, _sets) = DbContextMockFactory.Create();
        _emailService = Substitute.For<IEmailService>();
        _verificationCodeService = Substitute.For<IVerificationCodeService>();
        _verificationCodeService.CreateCodeAsync(Arg.Any<int>(), Arg.Any<Domain.Enums.VerificationCodeType>(), Arg.Any<CancellationToken>())
            .Returns("123456");
        _handler = new ResendVerificationHandler(_db, _emailService, _verificationCodeService);
    }

    [Fact]
    public async Task Handle_ValidEmail_SendsVerificationCode()
    {
        var user = new UserBuilder().WithId(1).WithEmail("test@example.com").AsEmailNotVerified().Build();
        _sets.Users.Add(user);
        DbContextMockFactory.Refresh(_db, _sets);
        var command = new ResendVerificationCommand("test@example.com");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsError.Should().BeFalse();
        await _emailService.Received(1).SendVerificationCodeAsync(
            "test@example.com", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MailUnavailable_ReturnsGenericSuccessAndRecordsFailure()
    {
        var user = new UserBuilder().WithId(1).WithEmail("test@example.com").AsEmailNotVerified().Build();
        _sets.Users.Add(user);
        DbContextMockFactory.Refresh(_db, _sets);
        _emailService.SendVerificationCodeAsync(user.Email, "123456", CancellationToken.None)
            .Returns(Task.FromException(new EmailDeliveryException()));

        var result = await _handler.Handle(new ResendVerificationCommand(user.Email), CancellationToken.None);

        result.IsError.Should().BeFalse();
        _sets.EmailLogs.Should().ContainSingle()
            .Which.Status.Should().Be("failed");
    }

    [Fact]
    public async Task Handle_UserNotFound_ReturnsSilentSuccess()
    {
        var command = new ResendVerificationCommand("nonexistent@example.com");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsError.Should().BeFalse();
        await _emailService.DidNotReceive().SendVerificationCodeAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AlreadyVerified_ReturnsSilentSuccess()
    {
        var user = new UserBuilder().WithId(1).WithEmail("test@example.com").Build();
        _sets.Users.Add(user);
        DbContextMockFactory.Refresh(_db, _sets);
        var command = new ResendVerificationCommand("test@example.com");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsError.Should().BeFalse();
        await _emailService.DidNotReceive().SendVerificationCodeAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
