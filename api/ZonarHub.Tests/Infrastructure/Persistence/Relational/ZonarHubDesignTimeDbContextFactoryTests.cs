using Microsoft.EntityFrameworkCore;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

public sealed class ZonarHubDesignTimeDbContextFactoryTests
{
    [Fact]
    public void Create_UsesTheEnvironmentConnectionString_WhenSet()
    {
        const string connectionString = "Host=migrations.example.test;Database=zonarhub;Username=ci";

        using var context = ZonarHubDesignTimeDbContextFactory.Create(
            name => name == "ConnectionStrings__ZonarHub" ? connectionString : null);

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        Assert.Equal(connectionString + ";GSS Encryption Mode=Disable", context.Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Create_FallsBackToTheLocalDatabase_WhenUnset(string? configured)
    {
        using var context = ZonarHubDesignTimeDbContextFactory.Create(_ => configured);

        Assert.Equal(
            "Host=localhost;Port=5432;Database=zonarhub;Username=postgres;Password=postgres;GSS Encryption Mode=Disable",
            context.Database.GetConnectionString());
    }

    [Fact]
    public void CreateDbContext_BuildsAPostgreSqlContextForTheEfTools()
    {
        using var context = new ZonarHubDesignTimeDbContextFactory().CreateDbContext([]);

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
    }
}
