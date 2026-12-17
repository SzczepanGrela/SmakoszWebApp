namespace Smakosz.Application.Features.Auth.Dtos;

public sealed record PendingRegistration(int UserId, string SecurityStamp);
