using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.AdminTournaments;
using ZonarHub.Application.Features.AdminTournaments.Create;
using ZonarHub.Application.Features.AdminTournaments.Delete;
using ZonarHub.Application.Features.AdminTournaments.GetAll;
using ZonarHub.Application.Features.AdminTournaments.GetById;
using ZonarHub.Application.Features.AdminTournaments.Update;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.AdminUsers;
using ZonarHub.Tests.Application.PublicTournaments;

namespace ZonarHub.Tests.Application.AdminTournaments;

public class AdminTournamentsListAccessTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task SystemAdmin_CanListAnotherTenantsOrganization()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var caller = await h.Users.SeedUserAsync(UserRole.SystemAdmin, tenantId: null, "root@zonarhub.dev", "Root");
        var org = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A");
        var tournament = h.Tournaments.Seed(org.Id.Value, "Open A");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(org.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(tournament.Id, Assert.Single(result.Value).Id);
        Assert.Equal([org.Id.Value], h.Tournaments.ListedOrganizationIds);
    }

    [Fact]
    public async Task TenantAdmin_CanListOwnTenantOrganization()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var tenant = Guid.NewGuid();
        var caller = await h.Users.SeedUserAsync(UserRole.Admin, tenant, "admin@zonarhub.dev", "Admin");
        var org = await h.Users.SeedOrganizationAsync(tenant, "Org A");
        var tournament = h.Tournaments.Seed(org.Id.Value, "Open A");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(org.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(tournament.Id, Assert.Single(result.Value).Id);
    }

    [Fact]
    public async Task TenantAdmin_AnotherTenantsOrganization_IsForbiddenWithoutListing()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var caller = await h.Users.SeedUserAsync(UserRole.Admin, Guid.NewGuid(), "admin@zonarhub.dev", "Admin");
        var foreignOrg = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Foreign Org");
        h.Tournaments.Seed(foreignOrg.Id.Value, "Foreign Open");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(foreignOrg.Id.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AdminTournamentErrors.Forbidden, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }

    [Fact]
    public async Task TenantAdminWithoutTenant_IsForbiddenWithoutListing()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var caller = await h.Users.SeedUserAsync(UserRole.Admin, tenantId: null, "admin@zonarhub.dev", "Admin");
        var org = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(org.Id.Value), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.Forbidden, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }

    [Theory]
    [InlineData(UserRole.SystemAdmin)]
    [InlineData(UserRole.Admin)]
    public async Task UnknownOrganization_IsForbiddenWithoutListing(UserRole role)
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var caller = await h.Users.SeedUserAsync(role, Guid.NewGuid(), "admin@zonarhub.dev", "Admin");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.Forbidden, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }

    [Fact]
    public async Task UnauthenticatedCaller_IsForbiddenWithoutListing()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var org = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A");

        var result = await h.List.Handle(new GetTournamentsQuery(org.Id.Value), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.Forbidden, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }

    [Fact]
    public async Task UnknownCaller_IsForbiddenWithoutListing()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var org = await h.Users.SeedOrganizationAsync(Guid.NewGuid(), "Org A");
        h.Users.CurrentUser.Authenticate(Guid.NewGuid(), "ghost@zonarhub.dev");

        var result = await h.List.Handle(new GetTournamentsQuery(org.Id.Value), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.Forbidden, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }

    [Fact]
    public async Task EmptyOrganizationId_FailsWithOrganizationRequired()
    {
        var h = new AdminTournamentsListTestHarness(Now);
        var caller = await h.Users.SeedUserAsync(UserRole.SystemAdmin, tenantId: null, "root@zonarhub.dev", "Root");
        h.Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);

        var result = await h.List.Handle(new GetTournamentsQuery(Guid.Empty), CancellationToken.None);

        Assert.Equal(AdminTournamentErrors.OrganizationRequired, result.Error);
        Assert.Empty(h.Tournaments.ListedOrganizationIds);
    }
}

/// <summary>
/// Wires the real tournament handlers to the in-memory user/organization stores and a recording tournament repository.
/// </summary>
internal sealed class AdminTournamentsListTestHarness
{
    public AdminTournamentsListTestHarness(DateTime nowUtc)
    {
        Users = new AdminUsersTestHarness(nowUtc);
        Tournaments = new RecordingTournamentAdminRepository(nowUtc);
        Genders = FakeGenderRepository.Seeded(nowUtc);
        List = new GetTournamentsHandler(Users.CurrentUser, Users.Users, Users.Organizations, Tournaments);
        GetById = new GetTournamentByIdHandler(Users.CurrentUser, Users.Users, Users.Organizations, Tournaments);
        Create = new CreateTournamentHandler(Users.CurrentUser, Users.Users, Users.Organizations, Tournaments, Genders, Modalities, Users.Clock);
        Update = new UpdateTournamentHandler(Users.CurrentUser, Users.Users, Users.Organizations, Tournaments, Genders, Modalities, Users.Clock);
        Delete = new DeleteTournamentHandler(Users.CurrentUser, Users.Users, Users.Organizations, Tournaments);
    }

    public AdminUsersTestHarness Users { get; }
    public RecordingTournamentAdminRepository Tournaments { get; }
    public FakeGenderRepository Genders { get; }

    /// <summary>The modality catalog; empty unless a test adds modalities (a tournament without one is not a teams tournament).</summary>
    public ZonarHub.Tests.Application.Registrations.InMemoryModalityRepository Modalities { get; } = new();
    public GetTournamentsHandler List { get; }
    public GetTournamentByIdHandler GetById { get; }
    public CreateTournamentHandler Create { get; }
    public UpdateTournamentHandler Update { get; }
    public DeleteTournamentHandler Delete { get; }
}

internal sealed class RecordingTournamentAdminRepository(DateTime nowUtc) : ITournamentAdminRepository
{
    private readonly List<TournamentAdminDto> _rows = [];

    public List<Guid> ListedOrganizationIds { get; } = [];

    public List<TournamentAdminDto> Added { get; } = [];

    public List<TournamentAdminDto> Updated { get; } = [];

    public List<Guid> DeletedIds { get; } = [];

    /// <summary>Every accepted close (<c>close:{id}</c>) or reopen (<c>reopen:{id}</c>) that changed the stored state.</summary>
    public List<string> RegistrationClosings { get; } = [];

    /// <summary>Number of upcoming saves that fail as if the public slug hit the unique index.</summary>
    public int PublicSlugConflictsToThrow { get; set; }

    /// <summary>Every public slug offered to AddAsync/UpdateAsync, including the rejected ones.</summary>
    public List<string?> AttemptedPublicSlugs { get; } = [];

    /// <summary>Stores a tournament from 2026-06-01 to 2026-06-02 unless other dates are given.</summary>
    public TournamentAdminDto Seed(
        Guid organizationId,
        string name,
        bool isPublic = false,
        string? publicSlug = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? status = null)
    {
        var row = new TournamentAdminDto(
            Guid.NewGuid(), organizationId, name, null, null, Guid.NewGuid(), null, null, null, null, null, status,
            startDate ?? new DateOnly(2026, 6, 1), endDate ?? new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
            null, null, null, null, null, true, [], nowUtc, nowUtc, isPublic, publicSlug);
        _rows.Add(row);
        return row;
    }

    private void ThrowIfSlugConflict(TournamentAdminDto tournament)
    {
        AttemptedPublicSlugs.Add(tournament.PublicSlug);
        if (PublicSlugConflictsToThrow > 0)
        {
            PublicSlugConflictsToThrow--;
            throw new TournamentPublicSlugConflictException(tournament.PublicSlug ?? string.Empty);
        }
    }

    public Task<IReadOnlyList<TournamentAdminDto>> ListByOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        ListedOrganizationIds.Add(organizationId);
        IReadOnlyList<TournamentAdminDto> rows = _rows.Where(row => row.OrganizationId == organizationId).ToList();
        return Task.FromResult(rows);
    }

    public Task<TournamentAdminDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_rows.SingleOrDefault(row => row.Id == id));

    public Task<TournamentAdminDto> AddAsync(TournamentAdminDto tournament, CancellationToken cancellationToken = default)
    {
        ThrowIfSlugConflict(tournament);
        Added.Add(tournament);
        _rows.Add(tournament);
        return Task.FromResult(tournament);
    }

    public Task<TournamentAdminDto> UpdateAsync(TournamentAdminDto tournament, CancellationToken cancellationToken = default)
    {
        ThrowIfSlugConflict(tournament);
        Updated.Add(tournament);
        _rows.RemoveAll(row => row.Id == tournament.Id);
        _rows.Add(tournament);
        return Task.FromResult(tournament);
    }

    public Task SetRegistrationsClosedAsync(Guid id, bool closed, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var index = _rows.FindIndex(row => row.Id == id);
        if (index >= 0 && _rows[index].RegistrationsClosed != closed)
        {
            RegistrationClosings.Add($"{(closed ? "close" : "reopen")}:{id}");
            _rows[index] = _rows[index] with
            {
                RegistrationsClosed = closed,
                RegistrationsClosedAtUtc = closed ? nowUtc : null,
                UpdatedAtUtc = nowUtc,
            };
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        DeletedIds.Add(id);
        _rows.RemoveAll(row => row.Id == id);
        return Task.CompletedTask;
    }
}
