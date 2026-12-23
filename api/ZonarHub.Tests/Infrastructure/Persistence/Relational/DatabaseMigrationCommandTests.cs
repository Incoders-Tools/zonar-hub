using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[Collection(PostgreSqlCollection.Name)]
public sealed class DatabaseMigrationCommandTests(PostgreSqlFixture fixture)
{
    /// <summary>Every migration in the assembly; a fresh database applies all of them.</summary>
    private static readonly int AllMigrations = CountMigrations();

    private static int CountMigrations()
    {
        using var context = PostgreSqlFixture.CreateContext("Host=localhost;Database=unused");
        return context.Database.GetMigrations().Count();
    }

    [Theory]
    [InlineData(new[] { "--migrate" }, true)]
    [InlineData(new[] { "--urls", "http://+:8080", "--MIGRATE" }, true)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--migrations" }, false)]
    public void IsRequested_OnlyForTheMigrateSwitch(string[] args, bool expected)
    {
        Assert.Equal(expected, DatabaseMigrationCommand.IsRequested(args));
    }

    [Fact]
    public async Task Run_AppliesPendingMigrations_ThenFindsNothingToApply()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var configuration = Configuration("PostgreSql", connectionString);

        var first = await RunAsync(configuration);
        var second = await RunAsync(configuration);

        Assert.Equal((0, $"Database migration completed with PostgreSql: {AllMigrations} migration(s) applied.", ""), first);
        Assert.Equal((0, "Database migration completed with PostgreSql: 0 migration(s) applied.", ""), second);
        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        Assert.Equal(5, await context.Sports.CountAsync());
    }

    [Fact]
    public async Task Run_CreatesTheConfiguredSystemAdmin_AfterMigrating_OnlyOnce()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();
        var configuration = Configuration("PostgreSql", connectionString, ("Admin@Bootstrap.TEST", BootstrapPassword));

        var first = await RunAsync(configuration);
        var second = await RunAsync(configuration);

        Assert.Equal(
            (0, $"Database migration completed with PostgreSql: {AllMigrations} migration(s) applied.{Environment.NewLine}" +
                "System admin bootstrap: created the system administrator from Bootstrap:SystemAdmin:Email.", ""),
            first);
        Assert.Equal(
            (0, $"Database migration completed with PostgreSql: 0 migration(s) applied.{Environment.NewLine}" +
                "System admin bootstrap: the user from Bootstrap:SystemAdmin:Email already exists; nothing changed.", ""),
            second);
        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        var admin = await context.Users.SingleAsync();
        Assert.Equal(
            ("admin@bootstrap.test", "System Administrator", "system_admin", "role001", (Guid?)null, (Guid?)null, true, true),
            (admin.Email, admin.FullName, admin.Role, admin.RoleId, admin.TenantId, admin.OrganizationId, admin.IsEmailVerified, admin.IsActive));
        Assert.True(BCrypt.Net.BCrypt.Verify(BootstrapPassword, admin.PasswordHash));
    }

    [Fact]
    public async Task Run_WithAnInvalidBootstrapPassword_StillSucceeds_AndNamesOnlyTheSetting()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();

        var result = await RunAsync(Configuration("PostgreSql", connectionString, ("admin@bootstrap.test", "short")));

        Assert.Equal(
            (0, $"Database migration completed with PostgreSql: {AllMigrations} migration(s) applied.",
                "System admin bootstrap skipped: Bootstrap:SystemAdmin:Password is missing or shorter than 8 characters."),
            result);
        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        Assert.False(await context.Users.AnyAsync());
    }

    [Theory]
    [InlineData("Oracle", "Host=localhost", "Unsupported persistence provider: 'Oracle'. Supported providers: PostgreSql.")]
    [InlineData("PostgreSql", null, "ConnectionStrings:ZonarHub is required when Persistence:Provider is a relational provider.")]
    public async Task Run_FailsWithExitCodeOne_AndTheReason(string provider, string? connectionString, string reason)
    {
        var result = await RunAsync(Configuration(provider, connectionString));

        Assert.Equal((1, "", $"Database migration failed: {reason}"), result);
    }

    [Theory]
    [InlineData("Host=127.0.0.1;Port=1;Database=x;Username=u;Password=SuperSecretPw123;Timeout=3")]
    [InlineData("postgresql://u:SuperSecretPw123@127.0.0.1:1/db")]
    [InlineData("Host=127.0.0.1;Password=SuperSecretPw123;Bogus Key=1")]
    public async Task Run_WhenTheConnectionFails_ExitsOne_WithoutPrintingThePassword(string connectionString)
    {
        var (exitCode, output, error) = await RunAsync(Configuration("PostgreSql", connectionString));

        Assert.Equal(1, exitCode);
        Assert.StartsWith("Database migration failed: ", error, StringComparison.Ordinal);
        Assert.DoesNotContain("SuperSecretPw123", output + error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenCanceled_PropagatesTheCancellation_InsteadOfReportingAFailure()
    {
        var configuration = Configuration("PostgreSql", await fixture.CreateEmptyDatabaseAsync());
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        using var error = new StringWriter();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => DatabaseMigrationCommand.RunAsync(configuration, TextWriter.Null, error, canceled.Token));
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task Run_FromTheCommandLine_ReadsTheHostConfiguration()
    {
        var connectionString = await fixture.CreateEmptyDatabaseAsync();

        var migrated = await DatabaseMigrationCommand.RunAsync(
            ["--migrate", "--Persistence:Provider=PostgreSql", $"--ConnectionStrings:ZonarHub={connectionString}"]);
        var rejected = await DatabaseMigrationCommand.RunAsync(["--migrate", "--Persistence:Provider=Oracle"]);

        Assert.Equal((0, 1), (migrated, rejected));
        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    private const string BootstrapPassword = "S3cret-Bootstrap-Pw";

    private static IConfiguration Configuration(
        string provider,
        string? connectionString,
        (string Email, string Password)? systemAdmin = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = provider,
                ["ConnectionStrings:ZonarHub"] = connectionString,
                ["Bootstrap:SystemAdmin:Email"] = systemAdmin?.Email,
                ["Bootstrap:SystemAdmin:Password"] = systemAdmin?.Password,
            })
            .Build();

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(IConfiguration configuration)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await DatabaseMigrationCommand.RunAsync(configuration, output, error, CancellationToken.None);

        return (exitCode, output.ToString().TrimEnd(), error.ToString().TrimEnd());
    }
}
