using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Tenants;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Common;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// The production persistence registration (<c>Persistence:Provider=PostgreSql</c>) over the test class database,
/// with a settable clock. Each scope is one request: repositories plus its unit of work.
/// </summary>
internal sealed class TenancyTestHost : IAsyncDisposable
{
    internal static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

    private readonly ServiceProvider _provider;

    private TenancyTestHost(ServiceProvider provider, TestClock clock)
    {
        _provider = provider;
        Clock = clock;
    }

    public TestClock Clock { get; }

    public static async Task<TenancyTestHost> CreateAsync(PostgreSqlFixture fixture, Type testClass)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:Provider"] = "PostgreSql",
                ["ConnectionStrings:ZonarHub"] = await fixture.DatabaseForAsync(testClass),
            })
            .Build();

        var clock = new TestClock(Now);
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IClock>(clock)
            .AddPersistence(configuration)
            .BuildServiceProvider();

        return new TenancyTestHost(services, clock);
    }

    public Scope NewScope() => new(_provider.CreateScope());

    /// <summary>Reads committed state through a fresh context.</summary>
    public async Task<T> QueryAsync<T>(Func<ZonarHubDbContext, Task<T>> query)
    {
        using var scope = _provider.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>());
    }

    /// <summary>Stores rows directly, bypassing the repositories.</summary>
    public async Task InsertAsync(params object[] rows)
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ZonarHubDbContext>();
        context.AddRange(rows);
        await context.SaveChangesAsync();
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    internal sealed class Scope(IServiceScope scope) : IDisposable
    {
        public T Get<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

        public ZonarHubDbContext Context => Get<ZonarHubDbContext>();

        public Task<int> SaveAsync() => Get<IUnitOfWork>().SaveChangesAsync();

        public void Dispose() => scope.Dispose();
    }
}

/// <summary>
/// Valid rows and aggregates for the tenancy repository tests; every value the API sets is set.
/// </summary>
internal static class TenancyData
{
    internal static readonly Guid PadelSportId = Guid.Parse("1c65fdf8-76fc-4a91-a2b5-1d70791bfde1");
    internal static readonly Guid TenisSportId = Guid.Parse("f57e77a7-24ba-4fd3-a0d3-0b89df6222d2");
    internal static readonly Guid FutbolSportId = Guid.Parse("293aabec-31db-4f5a-9e22-8eb218f4d11a");

    internal static TenantRow TenantRow(Guid? id = null, string? key = null)
    {
        var tenantKey = key ?? "t-" + Guid.NewGuid().ToString("N");
        return new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = $"Tenant {tenantKey}",
            Key = tenantKey,
            ContactEmail = $"{tenantKey}@tenancy.test",
            PlanType = "pro",
            IsActive = true,
            CreatedAtUtc = TenancyTestHost.Now,
            UpdatedAtUtc = TenancyTestHost.Now,
        };
    }

    internal static OrganizationRow OrganizationRow(
        Guid tenantId,
        string displayName = "Club",
        Guid? id = null,
        string type = "estandar",
        bool isActive = true,
        DateTime? createdAtUtc = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        TenantId = tenantId,
        DisplayName = displayName,
        Type = type,
        IsActive = isActive,
        CreatedByUserId = Guid.NewGuid(),
        CreatedAtUtc = createdAtUtc ?? TenancyTestHost.Now,
        UpdatedAtUtc = createdAtUtc ?? TenancyTestHost.Now,
    };

    internal static UserRow UserRow(
        string email,
        string fullName = "Test User",
        string role = "user",
        string roleId = "role005",
        Guid? tenantId = null,
        Guid? organizationId = null,
        bool isActive = true,
        Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        Email = email,
        FullName = fullName,
        PasswordHash = "hash-" + email,
        Role = role,
        RoleId = roleId,
        TenantId = tenantId,
        OrganizationId = organizationId,
        IsActive = isActive,
        CreatedAtUtc = TenancyTestHost.Now,
        UpdatedAtUtc = TenancyTestHost.Now,
    };

    internal static UserOrganizationAssignmentRow AssignmentRow(Guid userId, Guid organizationId, int sortOrder = 0) => new()
    {
        UserId = userId,
        OrganizationId = organizationId,
        SortOrder = sortOrder,
        CreatedAtUtc = TenancyTestHost.Now,
    };

    internal static Tenant NewTenant(TenantPlanType planType = TenantPlanType.Pro) =>
        Tenant.Create(
            TenantId.New(), "Tenant", "t-" + Guid.NewGuid().ToString("N"), $"{Guid.NewGuid():N}@tenancy.test", planType, TenancyTestHost.Now).Value;

    internal static Organization NewOrganization(Guid tenantId, string displayName = "Club") =>
        Organization.Create(
            OrganizationId.New(), tenantId, displayName, null, null, OrganizationType.Estandar, null, Guid.NewGuid(), TenancyTestHost.Now).Value;

    internal static User NewUser(string? email = null, UserRole role = UserRole.User, Guid? tenantId = null, string? phone = null) =>
        User.Register(
            UserId.New(), email ?? $"{Guid.NewGuid():N}@tenancy.test", "Test User", phone, null, "hash", role, tenantId, TenancyTestHost.Now).Value;
}
