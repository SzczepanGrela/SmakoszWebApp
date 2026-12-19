using Smakosz.Application.Common.Interfaces;
using Smakosz.Application.Common.Models;
using Smakosz.Domain.Enums;

namespace Smakosz.Infrastructure.Services;

public class StubEmailService : IEmailService
{
    public Task SendVerificationCodeAsync(string email, string code, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendPasswordResetAsync(string email, string code, CancellationToken ct = default)
        => Task.CompletedTask;

    public virtual Task SendTwoFactorDisableCodeAsync(string email, string code, CancellationToken ct = default)
        => Task.CompletedTask;

    public virtual Task Send2faCodeAsync(string email, string code, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendContactConfirmationAsync(string email, string contactName, string subject, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendContactResponseAsync(string email, string responseText, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendNotificationDigestAsync(string email, string subject, IReadOnlyList<NotificationItem> notifications, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendAccountDeletionCodeAsync(string email, string code, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendAccountDeletionConfirmationAsync(string email, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendInvitationAsync(string email, string code, string username, UserRole role, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendSecurityPasswordChangedAsync(string email, string? ipAddress, string? countryCode, DateTime occurredAt, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendSecurityTwoFactorDisabledAsync(string email, string? ipAddress, string? countryCode, DateTime occurredAt, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendSecurityAccountLockedAsync(string email, int failedAttempts, DateTime lockUntil, string? ipAddress, string? countryCode, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task SendSecurityNewCountryLoginAsync(string email, string countryCode, string? ipAddress, string? userAgent, DateTime occurredAt, CancellationToken ct = default)
        => Task.CompletedTask;
}
