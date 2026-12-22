using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

public sealed class PostgreSqlProviderTests
{
    [Fact]
    public void Configure_DisablesGssEncryption_WhenTheConnectionStringDoesNotSetIt()
    {
        var configured = ConfiguredConnectionString("Host=db.example.test;Port=5433;Database=zonarhub;Username=app;Password=pw");

        var builder = new NpgsqlConnectionStringBuilder(configured);
        Assert.Equal(GssEncryptionMode.Disable, builder.GssEncryptionMode);
        Assert.Equal(("db.example.test", 5433, "zonarhub", "app", "pw"), (builder.Host, builder.Port, builder.Database, builder.Username, builder.Password));
    }

    [Theory]
    [InlineData("Host=db.example.test;GSS Encryption Mode=Prefer", GssEncryptionMode.Prefer)]
    [InlineData("Host=db.example.test;gss encryption mode=Require", GssEncryptionMode.Require)]
    [InlineData("Host=db.example.test;GssEncryptionMode=Prefer", GssEncryptionMode.Prefer)]
    [InlineData("Host=db.example.test;GSS Encryption Mode=Disable", GssEncryptionMode.Disable)]
    public void Configure_KeepsAnExplicitGssEncryptionMode(string connectionString, GssEncryptionMode expected)
    {
        var configured = ConfiguredConnectionString(connectionString);

        Assert.Equal(connectionString, configured);
        Assert.Equal(expected, new NpgsqlConnectionStringBuilder(configured).GssEncryptionMode);
    }

    [Theory]
    [InlineData("postgresql://u:pw@127.0.0.1:1/db")]
    [InlineData("Host=127.0.0.1;Bogus Key=1")]
    [InlineData("Host=127.0.0.1;Port=abc")]
    [InlineData("Host=127.0.0.1;Timeout=-5")]
    public void Configure_LeavesAStringNpgsqlCannotParse_ForNpgsqlToReport(string connectionString)
    {
        Assert.Equal(connectionString, ConfiguredConnectionString(connectionString));
    }

    [Fact]
    public void Configure_KeepsAQuotedPassword_WhenAddingTheGssDefault()
    {
        var builder = new NpgsqlConnectionStringBuilder(ConfiguredConnectionString("Host=db.example.test;Password=\"a;b=c\""));

        Assert.Equal(("a;b=c", GssEncryptionMode.Disable), (builder.Password, builder.GssEncryptionMode));
    }

    private static string? ConfiguredConnectionString(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ZonarHubDbContext>();
        new PostgreSqlProvider().Configure(options, connectionString);

        using var context = new ZonarHubDbContext(options.Options);
        return context.Database.GetConnectionString();
    }
}
