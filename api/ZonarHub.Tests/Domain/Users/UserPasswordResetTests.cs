using ZonarHub.Domain.Users;

namespace ZonarHub.Tests.Domain.Users;

public sealed class UserPasswordResetTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ResetPassword_RevokesTheRefreshToken()
    {
        var user = CreateUserWithRefreshToken();
        user.SetPasswordResetToken("reset-token", NowUtc.AddMinutes(10));

        var result = user.ResetPassword("reset-token", "new-hash", NowUtc);

        Assert.True(result.IsSuccess);
        Assert.Null(user.RefreshToken);
        Assert.Null(user.RefreshTokenExpiresAtUtc);
    }

    [Fact]
    public void ResetPassword_WithAWrongToken_KeepsTheRefreshToken()
    {
        var user = CreateUserWithRefreshToken();
        user.SetPasswordResetToken("reset-token", NowUtc.AddMinutes(10));

        var result = user.ResetPassword("other-token", "new-hash", NowUtc);

        Assert.True(result.IsFailure);
        Assert.Equal("refresh-token", user.RefreshToken);
    }

    private static User CreateUserWithRefreshToken()
    {
        var user = User.Register(
            UserId.New(),
            "player@example.test",
            "Player",
            phone: null,
            birthDate: null,
            passwordHash: "old-hash",
            role: UserRole.Admin,
            tenantId: Guid.NewGuid(),
            nowUtc: NowUtc).Value;
        user.SetRefreshToken("refresh-token", NowUtc.AddDays(7));
        return user;
    }
}
