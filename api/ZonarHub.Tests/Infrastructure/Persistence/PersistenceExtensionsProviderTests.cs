using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Configuration;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Tests.Infrastructure.Persistence;

public sealed class PersistenceExtensionsProviderTests
{
    private const string ConnectionString = "Host=db.example.test;Database=zonarhub;Username=app";

    [Theory]
    [InlineData("PostgreSql")]
    [InlineData("postgresql")]
    public void PostgreSql_RegistersTheEfCoreUnitOfWorkAndNpgsqlContext(string provider)
    {
        using var services = Build(new() { ["Persistence:Provider"] = provider, ["ConnectionStrings:ZonarHub"] = ConnectionString });
        using var scope = services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>();

        Assert.IsType<EfUnitOfWork>(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        Assert.Equal(ConnectionString + ";GSS Encryption Mode=Disable", context.Database.GetConnectionString());
        Assert.IsType<NpgsqlDatabaseErrorClassifier>(scope.ServiceProvider.GetRequiredService<IDatabaseErrorClassifier>());
        Assert.Equal("PostgreSql", scope.ServiceProvider.GetRequiredService<IRelationalProvider>().Name);
    }

    [Fact]
    public void MissingProviderKey_DefaultsToPostgreSql_LikeTheTrackedSettings()
    {
        using var services = Build(new() { ["ConnectionStrings:ZonarHub"] = ConnectionString });
        using var scope = services.CreateScope();
        var apiRoot = Path.GetDirectoryName(DotEnvFile.FindRepositoryFile(AppContext.BaseDirectory))!;
        var tracked = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(apiRoot, "ZonarHub.ApiService", "appsettings.json"))
            .Build();
        var development = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(apiRoot, "ZonarHub.ApiService", "appsettings.Development.json"))
            .Build();

        Assert.IsType<EfUnitOfWork>(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Equal("PostgreSql", scope.ServiceProvider.GetRequiredService<IRelationalProvider>().Name);
        Assert.Equal("PostgreSql", tracked["Persistence:Provider"]);
        Assert.Equal("PostgreSql", development["Persistence:Provider"]);
        Assert.False(string.IsNullOrWhiteSpace(development["ConnectionStrings:ZonarHub"]));
    }

    [Theory]
    [InlineData("Oracle")]
    [InlineData("SqlServer")]
    public void UnknownProvider_IsRejected_ListingTheSupportedProviders(string provider)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => Build(new() { ["Persistence:Provider"] = provider, ["ConnectionStrings:ZonarHub"] = ConnectionString }));

        Assert.Equal($"Unsupported persistence provider: '{provider}'. Supported providers: PostgreSql.", exception.Message);
    }

    [Fact]
    public void PostgreSql_WithoutConnectionString_FailsWhenTheContextIsResolved()
    {
        using var services = Build(new() { ["Persistence:Provider"] = "PostgreSql" });
        using var scope = services.CreateScope();

        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>().Database.GetConnectionString());

        Assert.Equal(
            "ConnectionStrings:ZonarHub is required when Persistence:Provider is a relational provider.",
            exception.Message);
    }

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection().AddPersistence(configuration).BuildServiceProvider();
    }
}
