using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Auth.RefreshToken;
using ZonarHub.Domain.Tenants;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Auth;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Application.Auth;

public sealed class RefreshTokenHandlerTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Refresh_WithValidToken_IssuesNewAccessTokenAndRotatesRefreshToken()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        var user = await h.CreateUserAsync(tenant.Id.Value, refreshToken: "old-refresh", expiresAtUtc: Now.AddDays(3));
        var organizationId = Guid.NewGuid();
        Assert.True(user.AssignOrganization(organizationId, Now).IsSuccess);

        var result = await h.Refresh.Handle(new RefreshTokenCommand("old-refresh"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var response = result.Value;
        Assert.Equal($"access-{user.Id.Value}", response.AccessToken);
        Assert.Equal("refresh-1", response.RefreshToken);
        Assert.Equal("Bearer", response.TokenType);
        Assert.Equal(Now.AddMinutes(30), response.ExpiresAtUtc);
        Assert.Equal(user.Id.Value.ToString(), response.User.Id);
        Assert.Equal("admin", response.User.Role);
        Assert.Equal(organizationId.ToString(), response.User.OrganizationId);
        Assert.Equal(tenant.Id.Value.ToString(), response.Tenant!.Id);

        var stored = await h.Users.GetByIdAsync(user.Id);
        Assert.Equal("refresh-1", stored!.RefreshToken);
        Assert.Equal(Now.AddDays(7), stored.RefreshTokenExpiresAtUtc);
        Assert.Equal(1, h.UnitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Refresh_WithRotatedToken_IsRejected()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "old-refresh", expiresAtUtc: Now.AddDays(3));

        var first = await h.Refresh.Handle(new RefreshTokenCommand("old-refresh"), CancellationToken.None);
        Assert.True(first.IsSuccess);

        var reused = await h.Refresh.Handle(new RefreshTokenCommand("old-refresh"), CancellationToken.None);

        Assert.True(reused.IsFailure);
        Assert.Equal(UserErrors.InvalidRefreshToken, reused.Error);

        var next = await h.Refresh.Handle(new RefreshTokenCommand(first.Value.RefreshToken), CancellationToken.None);
        Assert.True(next.IsSuccess);
        Assert.Equal("refresh-2", next.Value.RefreshToken);
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_IsRejectedAndLeavesStoredTokenUnchanged()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        var user = await h.CreateUserAsync(tenant.Id.Value, refreshToken: "expired-refresh", expiresAtUtc: Now.AddSeconds(-1));

        var result = await h.Refresh.Handle(new RefreshTokenCommand("expired-refresh"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.InvalidRefreshToken, result.Error);
        var stored = await h.Users.GetByIdAsync(user.Id);
        Assert.Equal("expired-refresh", stored!.RefreshToken);
        Assert.Equal(0, h.UnitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Refresh_WithTokenExpiringExactlyNow_IsRejected()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "edge-refresh", expiresAtUtc: Now);

        var result = await h.Refresh.Handle(new RefreshTokenCommand("edge-refresh"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.InvalidRefreshToken, result.Error);
    }

    [Theory]
    [InlineData("unknown-refresh")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Refresh_WithUnknownOrBlankToken_IsRejected(string token)
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        await h.CreateUserAsync(tenant.Id.Value, refreshToken: "known-refresh", expiresAtUtc: Now.AddDays(3));

        var result = await h.Refresh.Handle(new RefreshTokenCommand(token), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.InvalidRefreshToken, result.Error);
        Assert.Equal(0, h.UnitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Refresh_WithRevokedToken_IsRejected()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        var user = await h.CreateUserAsync(tenant.Id.Value, refreshToken: "revoked-refresh", expiresAtUtc: Now.AddDays(3));
        user.RevokeRefreshToken();

        var result = await h.Refresh.Handle(new RefreshTokenCommand("revoked-refresh"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.InvalidRefreshToken, result.Error);
    }

    [Fact]
    public async Task Refresh_ForInactiveUser_IsRejectedAndLeavesStoredTokenUnchanged()
    {
        var h = new RefreshTestHarness(Now);
        var tenant = await h.CreateTenantAsync();
        var user = await h.CreateUserAsync(tenant.Id.Value, refreshToken: "inactive-refresh", expiresAtUtc: Now.AddDays(3));
        Assert.True(user.UpdateAdminProfile(user.FullName, null, user.Role, isActive: false, null, Now).IsSuccess);

        var result = await h.Refresh.Handle(new RefreshTokenCommand("inactive-refresh"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.Inactive, result.Error);
        var stored = await h.Users.GetByIdAsync(user.Id);
        Assert.Equal("inactive-refresh", stored!.RefreshToken);
        Assert.Equal(0, h.UnitOfWork.SaveChangesCalls);
    }

    internal sealed class RefreshTestHarness
    {
        private readonly DateTime _nowUtc;

        public RefreshTestHarness(DateTime nowUtc)
        {
            _nowUtc = nowUtc;
            Users = new InMemoryUserRepository(new InMemoryUserStore());
            Tenants = new InMemoryTenantRepository(new InMemoryTenantStore());
            Assignments = new InMemoryUserOrganizationAssignmentRepository(new InMemoryUserOrganizationAssignmentStore());
            UnitOfWork = new CountingUnitOfWork();

            Refresh = new RefreshTokenHandler(
                Users,
                Assignments,
                Tenants,
                new SequentialJwtTokenService(nowUtc.AddMinutes(30)),
                UnitOfWork,
                new TestClock(nowUtc));
        }

        public InMemoryUserRepository Users { get; }
        public InMemoryTenantRepository Tenants { get; }
        public InMemoryUserOrganizationAssignmentRepository Assignments { get; }
        public CountingUnitOfWork UnitOfWork { get; }
        public RefreshTokenHandler Refresh { get; }

        public async Task<Tenant> CreateTenantAsync()
        {
            var tenant = Tenant.Create(TenantId.New(), "Tenant A", "tenant-a", "owner@zonar.dev", TenantPlanType.Starter, _nowUtc);
            Assert.True(tenant.IsSuccess);
            await Tenants.AddAsync(tenant.Value, CancellationToken.None);
            return tenant.Value;
        }

        public async Task<User> CreateUserAsync(Guid tenantId, string refreshToken, DateTime expiresAtUtc)
        {
            var registered = User.Register(
                UserId.New(),
                "admin@tenant-a.dev",
                "Tenant Admin",
                phone: null,
                birthDate: null,
                passwordHash: new PasswordHasher().Hash("Password123!"),
                role: UserRole.Admin,
                tenantId: tenantId,
                nowUtc: _nowUtc);
            Assert.True(registered.IsSuccess);

            var user = registered.Value;
            user.SetRefreshToken(refreshToken, expiresAtUtc);
            await Users.AddAsync(user, CancellationToken.None);
            return user;
        }
    }

    internal sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(0);
        }
    }

    private sealed class SequentialJwtTokenService(DateTime expiresAtUtc) : IJwtTokenService
    {
        private int _issued;

        public string GenerateAccessToken(User user) => $"access-{user.Id.Value}";

        public string GenerateRefreshToken() => $"refresh-{++_issued}";

        public DateTime AccessTokenExpiresAt() => expiresAtUtc;

        public string GenerateImpersonationToken(User target, User realUser, Guid sessionId, DateTimeOffset expiresAt) =>
            $"imp-{target.Id.Value}-as-{realUser.Id.Value}";
    }
}
