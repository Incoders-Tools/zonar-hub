using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.ApiService.Configuration;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using SupabaseUnitOfWork = ZonarHub.Infrastructure.Persistence.Supabase.UnitOfWork;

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
        Assert.Equal(ConnectionString, context.Database.GetConnectionString());
        Assert.IsType<NpgsqlDatabaseErrorClassifier>(scope.ServiceProvider.GetRequiredService<IDatabaseErrorClassifier>());
        Assert.Equal("PostgreSql", scope.ServiceProvider.GetRequiredService<IRelationalProvider>().Name);
    }

    [Theory]
    [InlineData("Supabase")]
    [InlineData("SUPABASE")]
    public void Supabase_KeepsThePostgrestAdapter(string provider)
    {
        using var services = Build(SupabaseSettings(provider));
        using var scope = services.CreateScope();

        Assert.IsType<SupabaseUnitOfWork>(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Null(scope.ServiceProvider.GetService<ZonarHubDbContext>());
    }

    [Fact]
    public void MissingProviderKey_StaysOnSupabase_WhileTrackedSettingsSelectPostgreSql()
    {
        using var services = Build(SupabaseSettings(provider: null));
        using var scope = services.CreateScope();
        var apiRoot = Path.GetDirectoryName(DotEnvFile.FindRepositoryFile(AppContext.BaseDirectory))!;
        var tracked = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(apiRoot, "ZonarHub.ApiService", "appsettings.json"))
            .Build();

        Assert.IsType<SupabaseUnitOfWork>(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Equal("PostgreSql", tracked["Persistence:Provider"]);
    }

    [Fact]
    public void UnknownProvider_IsRejected_ListingTheSupportedProviders()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build(new() { ["Persistence:Provider"] = "Oracle" }));

        Assert.Equal("Unsupported persistence provider: 'Oracle'. Supported providers: PostgreSql, Supabase.", exception.Message);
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

    private static Dictionary<string, string?> SupabaseSettings(string? provider)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Supabase:Url"] = "https://synthetic.supabase.test",
            ["Supabase:Key"] = "sb_secret_synthetic-test-value",
        };
        if (provider is not null)
        {
            settings["Persistence:Provider"] = provider;
        }

        return settings;
    }

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection().AddPersistence(configuration).BuildServiceProvider();
    }
}
