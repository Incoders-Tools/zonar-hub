using ZonarHub.Domain.Users;

namespace ZonarHub.Tests.Domain.Users;

public sealed class UserSystemAdminTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreateSystemAdmin_IsAnActiveVerifiedSystemAdmin_WithoutTenantOrOrganization()
    {
        var id = UserId.New();

        var result = User.CreateSystemAdmin(id, "  Admin@Example.TEST ", " System Administrator ", "hash", Now);

        Assert.True(result.IsSuccess);
        var user = result.Value;
        Assert.Equal(id, user.Id);
        Assert.Equal("admin@example.test", user.Email);
        Assert.Equal("System Administrator", user.FullName);
        Assert.Equal("hash", user.PasswordHash);
        Assert.Equal(UserRole.SystemAdmin, user.Role);
        Assert.Null(user.TenantId);
        Assert.Null(user.OrganizationId);
        Assert.Null(user.Phone);
        Assert.Null(user.BirthDate);
        Assert.True(user.IsEmailVerified);
        Assert.True(user.IsActive);
        Assert.Null(user.VerificationCode);
        Assert.Equal((Now, Now), (user.CreatedAtUtc, user.UpdatedAtUtc));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateSystemAdmin_WithoutEmail_FailsLikeRegistration(string email)
    {
        var result = User.CreateSystemAdmin(UserId.New(), email, "System Administrator", "hash", Now);

        Assert.True(result.IsFailure);
        Assert.Equal(UserErrors.EmailRequired, result.Error);
    }
}
