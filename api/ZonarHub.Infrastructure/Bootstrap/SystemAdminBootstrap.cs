using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Common;
using ZonarHub.Domain.Users;

namespace ZonarHub.Infrastructure.Bootstrap;

/// <summary>
/// Creates the first system administrator from <c>Bootstrap:SystemAdmin:Email</c> and
/// <c>Bootstrap:SystemAdmin:Password</c>; the <c>--migrate</c> command runs it after the migrations succeed.
/// It never changes an existing user, so it is a no-op once the account exists. A missing or invalid setting is
/// reported by name and skipped instead of failing the deploy. The password is never written anywhere.
/// </summary>
internal sealed class SystemAdminBootstrap(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    IClock clock)
{
    internal const string EmailSetting = "Bootstrap:SystemAdmin:Email";
    internal const string PasswordSetting = "Bootstrap:SystemAdmin:Password";
    internal const string FullName = "System Administrator";

    public async Task RunAsync(
        IConfiguration configuration,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var email = configuration[EmailSetting]?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return;
        }

        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
        {
            await error.WriteLineAsync($"System admin bootstrap skipped: {EmailSetting} is not a valid email address.");
            return;
        }

        try
        {
            if (await users.ExistsByEmailAsync(email, cancellationToken))
            {
                await output.WriteLineAsync(
                    $"System admin bootstrap: the user from {EmailSetting} already exists; nothing changed.");
                return;
            }

            var password = configuration[PasswordSetting];
            if (!PasswordPolicy.IsSatisfiedBy(password))
            {
                await error.WriteLineAsync(
                    $"System admin bootstrap skipped: {PasswordSetting} is missing or shorter than " +
                    $"{PasswordPolicy.MinimumLength} characters.");
                return;
            }

            // The email is not empty here, the only reason the factory fails.
            var admin = User.CreateSystemAdmin(UserId.New(), email, FullName, hasher.Hash(password!), clock.UtcNow).Value;
            await users.AddAsync(admin, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await output.WriteLineAsync($"System admin bootstrap: created the system administrator from {EmailSetting}.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The migrations already succeeded; a failed bootstrap is reported without failing the deploy. Provider
            // messages never contain the password, which only reaches the database hashed.
            await error.WriteLineAsync($"System admin bootstrap failed: {exception.Message}");
        }
    }
}
