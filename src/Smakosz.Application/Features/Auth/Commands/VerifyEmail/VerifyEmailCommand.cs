using System.Text.Json.Serialization;
using ErrorOr;
using MediatR;
using Smakosz.Application.Features.Auth.Dtos;

namespace Smakosz.Application.Features.Auth.Commands.VerifyEmail;

public record VerifyEmailCommand(string Email, string Code) : IRequest<ErrorOr<AuthResultDto?>>
{
    [JsonIgnore]
    public PendingRegistration? Registration { get; init; }
}
