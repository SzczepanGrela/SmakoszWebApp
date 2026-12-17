using System.Text.Json.Serialization;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Entities;

namespace Smakosz.Application.Features.Auth.Dtos;

public class AuthResultDto
{
    public string AccessToken { get; init; } = default!;
    public string RefreshToken { get; init; } = default!;
    public DateTime ExpiresAt { get; init; }
    public DateTime RefreshTokenExpiresAt { get; init; }
    public required UserProfileDto User { get; init; }

    [JsonIgnore]
    public PendingLoginChallenge? PendingTwoFactor { get; init; }
}

public class UserProfileDto
{
    public static UserProfileDto FromUser(User user) => new()
    {
        PublicId = user.PublicId,
        Slug = user.Slug ?? string.Empty,
        Username = user.Username,
        Email = user.Email,
        AvatarUrl = user.AvatarUrl,
        Role = user.Role.ToString(),
        EmailVerified = user.EmailVerified
    };

    public Guid PublicId { get; init; }
    public string Slug { get; init; } = default!;
    public string Username { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string? AvatarUrl { get; init; }
    public string Role { get; init; } = default!;
    public bool EmailVerified { get; init; }
}
