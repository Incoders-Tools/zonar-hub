namespace ZonarHub.Application.Common;

/// <summary>
/// The rule every new account password meets, shared by registration and the system admin bootstrap.
/// </summary>
public static class PasswordPolicy
{
    public const int MinimumLength = 8;

    /// <summary>
    /// Whether the password is present, not only whitespace, and at least <see cref="MinimumLength"/> characters.
    /// </summary>
    public static bool IsSatisfiedBy(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length >= MinimumLength;
}
