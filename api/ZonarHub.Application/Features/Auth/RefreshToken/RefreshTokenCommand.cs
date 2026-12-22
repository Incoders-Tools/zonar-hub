using ZonarHub.Domain.Common;
using MediatR;

namespace ZonarHub.Application.Features.Auth.RefreshToken;

/// <summary>
/// Exchanges a refresh token issued at login, registration or a previous refresh for a new session.
/// </summary>
public sealed record RefreshTokenCommand(string RefreshToken)
    : IRequest<Result<AuthResponse>>;
