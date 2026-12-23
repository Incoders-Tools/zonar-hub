using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Auth.RefreshToken;

/// <summary>
/// Issues a new access token for the owner of a valid refresh token and rotates the refresh token,
/// so the presented one stops working. Unknown, revoked or expired tokens fail with
/// <see cref="UserErrors.InvalidRefreshToken"/>; inactive users fail with <see cref="UserErrors.Inactive"/>.
/// </summary>
public sealed class RefreshTokenHandler : IRequestHandler<RefreshTokenCommand, Result<AuthResponse>>
{
    private readonly IUserRepository _users;
    private readonly IUserOrganizationAssignmentRepository _assignments;
    private readonly ITenantRepository _tenants;
    private readonly IJwtTokenService _jwt;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RefreshTokenHandler(
        IUserRepository users,
        IUserOrganizationAssignmentRepository assignments,
        ITenantRepository tenants,
        IJwtTokenService jwt,
        IUnitOfWork unitOfWork,
        IClock clock)
    {
        _users = users;
        _assignments = assignments;
        _tenants = tenants;
        _jwt = jwt;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Result.Failure<AuthResponse>(UserErrors.InvalidRefreshToken);

        var now = _clock.UtcNow;
        var user = await _users.GetByRefreshTokenAsync(request.RefreshToken, cancellationToken);
        if (user?.RefreshTokenExpiresAtUtc is not { } expiresAtUtc || expiresAtUtc <= now)
            return Result.Failure<AuthResponse>(UserErrors.InvalidRefreshToken);

        if (!user.IsActive)
            return Result.Failure<AuthResponse>(UserErrors.Inactive);

        var accessToken = _jwt.GenerateAccessToken(user);
        var refreshToken = _jwt.GenerateRefreshToken();
        user.SetRefreshToken(refreshToken, now.AddDays(AuthSessionResponseBuilder.RefreshTokenDays));
        _users.Update(user);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var response = await AuthSessionResponseBuilder.BuildAsync(
            user,
            accessToken,
            refreshToken,
            _jwt.AccessTokenExpiresAt(),
            _tenants,
            _assignments,
            cancellationToken);

        return Result.Success(response);
    }
}
