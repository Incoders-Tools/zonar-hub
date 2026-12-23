using Microsoft.Extensions.Configuration;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Auth.Login;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Auth;
using ZonarHub.Infrastructure.Bootstrap;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Infrastructure.Bootstrap;

public sealed class SystemAdminBootstrapTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private const string Email = "admin@incoders.test";
    private const string Password = "S3cret-Bootstrap-Pw";

    private const string Created = "System admin bootstrap: created the system administrator from Bootstrap:SystemAdmin:Email.";
    private const string AlreadyExists = "System admin bootstrap: the user from Bootstrap:SystemAdmin:Email already exists; nothing changed.";
    private const string InvalidPassword = "System admin bootstrap skipped: Bootstrap:SystemAdmin:Password is missing or shorter than 8 characters.";
    private const string InvalidEmail = "System admin bootstrap skipped: Bootstrap:SystemAdmin:Email is not a valid email address.";

    [Fact]
    public async Task Run_CreatesAnActiveVerifiedSystemAdmin_WithTheHashedPassword()
    {
        var h = new Harness();

        var (output, error) = await h.RunAsync(Email, Password);

        Assert.Equal((Created, ""), (output, error));
        var user = await h.Users.GetByEmailAsync(Email);
        Assert.NotNull(user);
        Assert.Equal(UserRole.SystemAdmin, user!.Role);
        Assert.Equal("System Administrator", user.FullName);
        Assert.Null(user.TenantId);
        Assert.Null(user.OrganizationId);
        Assert.True(user.IsEmailVerified);
        Assert.True(user.IsActive);
        Assert.Equal(Now, user.CreatedAtUtc);
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.True(h.Hasher.Verify(Password, user.PasswordHash));
        Assert.Equal(1, h.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Run_Twice_CreatesTheUserOnce()
    {
        var h = new Harness();
        await h.RunAsync(Email, Password);
        var first = await h.Users.GetByEmailAsync(Email);

        var (output, error) = await h.RunAsync(Email, "Another-Password-1");

        Assert.Equal((AlreadyExists, ""), (output, error));
        var (users, total) = await h.Users.ListAsync(new UserQuery(null, null, null, null, 1, 50));
        Assert.Equal(1, total);
        Assert.Equal(first!.Id, users[0].Id);
        Assert.Equal(first.PasswordHash, users[0].PasswordHash);
        Assert.Equal(1, h.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Run_WhenTheEmailBelongsToAnExistingUser_NeverChangesItsPasswordOrRole()
    {
        var h = new Harness();
        var existing = User.Register(
            UserId.New(), Email, "Club Admin", null, null, h.Hasher.Hash("Original-Pw-1"), UserRole.Admin, Guid.NewGuid(), Now).Value;
        await h.Users.AddAsync(existing);

        var (output, error) = await h.RunAsync("  ADMIN@Incoders.TEST ", Password);

        Assert.Equal((AlreadyExists, ""), (output, error));
        var stored = await h.Users.GetByEmailAsync(Email);
        Assert.Equal(UserRole.Admin, stored!.Role);
        Assert.Equal(existing.PasswordHash, stored.PasswordHash);
        Assert.False(stored.IsEmailVerified);
        Assert.Equal(0, h.UnitOfWork.Saves);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Run_WithoutEmail_DoesNothing(string? email)
    {
        var h = new Harness();

        var (output, error) = await h.RunAsync(email, Password);

        Assert.Equal(("", ""), (output, error));
        Assert.Equal(0, (await h.Users.ListAsync(new UserQuery(null, null, null, null, 1, 50))).TotalCount);
        Assert.Equal(0, h.UnitOfWork.Saves);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("        ")]
    [InlineData("Short-1")]
    public async Task Run_WithAMissingOrInvalidPassword_ReportsTheSettingAndSkips(string? password)
    {
        var h = new Harness();

        var (output, error) = await h.RunAsync(Email, password);

        Assert.Equal(("", InvalidPassword), (output, error));
        Assert.Null(await h.Users.GetByEmailAsync(Email));
        Assert.Equal(0, h.UnitOfWork.Saves);
        if (!string.IsNullOrWhiteSpace(password))
        {
            Assert.DoesNotContain(password, output + error, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Admin <admin@example.test>")]
    public async Task Run_WithAnInvalidEmail_ReportsTheSettingAndSkips(string email)
    {
        var h = new Harness();

        var (output, error) = await h.RunAsync(email, Password);

        Assert.Equal(("", InvalidEmail), (output, error));
        Assert.Equal(0, (await h.Users.ListAsync(new UserQuery(null, null, null, null, 1, 50))).TotalCount);
    }

    [Fact]
    public async Task Run_WhenSavingFails_ReportsTheFailure_WithoutThrowingOrPrintingThePassword()
    {
        var h = new Harness(new ThrowingUnitOfWork());

        var (output, error) = await h.RunAsync(Email, Password);

        Assert.Equal("", output);
        Assert.Equal("System admin bootstrap failed: database unavailable", error);
        Assert.DoesNotContain(Password, error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenCanceled_PropagatesTheCancellation()
    {
        var h = new Harness();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => h.Bootstrap.RunAsync(Configuration(Email, Password), TextWriter.Null, TextWriter.Null, canceled.Token));
    }

    [Fact]
    public async Task CreatedSystemAdmin_CanLogIn()
    {
        var h = new Harness();
        await h.RunAsync(Email, Password);
        var login = new LoginHandler(
            h.Users,
            new InMemoryUserOrganizationAssignmentRepository(new InMemoryUserOrganizationAssignmentStore()),
            new InMemoryTenantRepository(new InMemoryTenantStore()),
            h.Hasher,
            new StubJwtTokenService(),
            new InMemoryUnitOfWork(),
            h.Clock);

        var result = await login.Handle(new LoginCommand(Email, Password), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Email, result.Value.User.Email);
        Assert.Equal("system_admin", result.Value.User.Role);
        Assert.Equal("role001", result.Value.User.RoleId);
        Assert.Null(result.Value.User.TenantIds);
        Assert.Null(result.Value.Tenant);
    }

    private static IConfiguration Configuration(string? email, string? password) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bootstrap:SystemAdmin:Email"] = email,
                ["Bootstrap:SystemAdmin:Password"] = password,
            })
            .Build();

    private sealed class Harness
    {
        public Harness(IUnitOfWork? unitOfWork = null)
        {
            Users = new InMemoryUserRepository(new InMemoryUserStore());
            UnitOfWork = new CountingUnitOfWork();
            Bootstrap = new SystemAdminBootstrap(Users, unitOfWork ?? UnitOfWork, Hasher, Clock);
        }

        public InMemoryUserRepository Users { get; }
        public CountingUnitOfWork UnitOfWork { get; }
        public PasswordHasher Hasher { get; } = new();
        public TestClock Clock { get; } = new(Now);
        public SystemAdminBootstrap Bootstrap { get; }

        public async Task<(string Output, string Error)> RunAsync(string? email, string? password)
        {
            using var output = new StringWriter();
            using var error = new StringWriter();

            await Bootstrap.RunAsync(Configuration(email, password), output, error, CancellationToken.None);

            return (output.ToString().TrimEnd(), error.ToString().TrimEnd());
        }
    }

    private sealed class CountingUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Saves++;
            return Task.FromResult(1);
        }
    }

    private sealed class ThrowingUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("database unavailable");
    }

    private sealed class StubJwtTokenService : IJwtTokenService
    {
        public string GenerateAccessToken(User user) => $"access-{user.Id.Value}";

        public string GenerateRefreshToken() => "refresh-token";

        public DateTime AccessTokenExpiresAt() => Now.AddMinutes(30);

        public string GenerateImpersonationToken(User target, User realUser, Guid sessionId, DateTimeOffset expiresAt) =>
            $"imp-{target.Id.Value}";
    }
}
