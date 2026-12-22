using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Users;
using MediatR;

namespace ZonarHub.Application.Features.Auth.Login;

public sealed class LoginHandler : IRequestHandler<LoginCommand, Result<AuthResponse>>
{
    private readonly IUserRepository _users;
    private readonly IUserOrganizationAssignmentRepository _assignments;
    private readonly ITenantRepository _tenants;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenService _jwt;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public LoginHandler(
        IUserRepository users,
        IUserOrganizationAssignmentRepository assignments,
        ITenantRepository tenants,
        IPasswordHasher hasher,
        IJwtTokenService jwt,
        IUnitOfWork unitOfWork,
        IClock clock)
    {
        _users = users;
        _assignments = assignments;
        _tenants = tenants;
        _hasher = hasher;
        _jwt = jwt;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByEmailAsync(request.Email, cancellationToken);
        if (user is null || !_hasher.Verify(request.Password, user.PasswordHash))
            return Result.Failure<AuthResponse>(UserErrors.InvalidCredentials);

        if (!user.IsActive)
            return Result.Failure<AuthResponse>(UserErrors.Inactive);

        if (!user.IsEmailVerified)
            return Result.Failure<AuthResponse>(UserErrors.EmailNotVerified);

        var accessToken = _jwt.GenerateAccessToken(user);
        var refreshToken = _jwt.GenerateRefreshToken();
        user.SetRefreshToken(refreshToken, _clock.UtcNow.AddDays(AuthSessionResponseBuilder.RefreshTokenDays));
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
