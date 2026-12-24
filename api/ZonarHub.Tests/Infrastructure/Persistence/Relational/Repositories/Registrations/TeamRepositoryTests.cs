using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations.RegistrationTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core teams (S1 of teams): the team and its ordered members saved atomically, the unique lowercase name per
/// organization and sport, status writes, the searches, the delete restricted by active registrations, and the team of a
/// registration in the registration store.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TeamRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly SportId Padel = new(TestRows.PadelSportId);
    private static readonly SportId Futbol = new(Guid.Parse("293aabec-31db-4f5a-9e22-8eb218f4d11a"));
    private static readonly DateTime Later = new(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Add_StoresTheTeamWithItsMembersInOrder_TheLowercaseName_AndReadsItBack()
    {
        var (db, organization, players) = await SeedAsync(3);
        var team = Team.CreatePendingApproval(
            TeamId.New(), organization, new TeamDetails("Los Halcones", Futbol, null, "https://img.test/h.png", "notas", [players[2], players[0]], players[0]), Created).Value;
        await using var context = Context(db);

        await Repository(context).AddAsync(team);

        Assert.Empty(context.ChangeTracker.Entries());
        var stored = (await Repository(context).GetByIdAsync(organization, team.Id))!;
        Assert.Equal(("Los Halcones", Futbol, "https://img.test/h.png", "notas"), (stored.Name, stored.SportId, stored.LogoUrl, stored.Notes));
        Assert.Equal([players[2], players[0]], stored.Members);
        Assert.Equal((players[0], TeamStatus.PendingApproval, (DateTime?)Created), (stored.CaptainPlayerId!.Value, stored.Status, stored.PendingSinceUtc));
        Assert.Equal((DateTimeKind.Utc, Created), (stored.CreatedAtUtc.Kind, stored.UpdatedAtUtc));
        Assert.Equal("los halcones", (await context.Teams.AsNoTracking().SingleAsync(t => t.Id == team.Id.Value)).NameNormalized);
        Assert.Null(await Repository(context).GetByIdAsync(new OrganizationId(Guid.NewGuid()), team.Id));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repository(context).AddAsync(null!));
    }

    [Fact]
    public async Task Add_TheSameNameInAnyCase_IsNameTakenPerOrganizationAndSport()
    {
        var (db, organization, _) = await SeedAsync(0);
        await using var context = Context(db);
        await Repository(context).AddAsync(New(organization, "Halcones", Futbol));

        var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).AddAsync(New(organization, " HALCONES ", Futbol)));
        await Repository(context).AddAsync(New(organization, "Halcones", Padel));

        Assert.Equal(TeamErrors.NameTaken, refused.Error);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(2, await context.Teams.CountAsync(t => t.OrganizationId == organization.Value));
    }

    [Fact]
    public async Task Update_ReplacesColumnsAndMembers_KeepsTheStatus_AndRefusesAnotherOrganizationsTeam()
    {
        var (db, organization, players) = await SeedAsync(3);
        var team = Team.CreatePendingApproval(TeamId.New(), organization, new TeamDetails("Halcones", Futbol, null, null, null, [players[0], players[1]], null), Created).Value;
        await using var context = Context(db);
        await Repository(context).AddAsync(team);
        var stored = (await Repository(context).GetByIdAsync(organization, team.Id))!;
        stored.Update(new TeamDetails("Águilas", Futbol, null, null, "x", [players[2], players[0]], players[2]), false, Later);

        await Repository(context).UpdateAsync(stored);

        var read = (await Repository(context).GetByIdAsync(organization, team.Id))!;
        Assert.Equal(("Águilas", "x", false, Later), (read.Name, read.Notes, read.IsActive, read.UpdatedAtUtc));
        Assert.Equal([players[2], players[0]], read.Members);
        Assert.Equal((players[2], TeamStatus.PendingApproval), (read.CaptainPlayerId!.Value, read.Status));
        var foreign = Team.Reconstitute(team.Id, new OrganizationId(Guid.NewGuid()), new TeamDetails("X", Futbol, null, null, null, [], null), true, TeamStatus.Active, null, Created, Later);
        Assert.Equal(TeamErrors.NotFound, (await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).UpdateAsync(foreign))).Error);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SetStatus_WritesOnlyTheStatusPendingTimeAndUpdateTime()
    {
        var (db, organization, players) = await SeedAsync(1);
        var team = Team.CreatePendingApproval(TeamId.New(), organization, new TeamDetails("Halcones", Futbol, null, null, null, [players[0]], null), Created).Value;
        await using var context = Context(db);
        await Repository(context).AddAsync(team);
        team.Approve(Later);

        await Repository(context).SetStatusAsync(team);

        var read = (await Repository(context).GetByIdAsync(organization, team.Id))!;
        Assert.Equal((TeamStatus.Active, (DateTime?)null, Later), (read.Status, read.PendingSinceUtc, read.UpdatedAtUtc));
        Assert.Equal([players[0]], read.Members);
        var foreign = Team.Reconstitute(TeamId.New(), organization, new TeamDetails("X", Futbol, null, null, null, [], null), true, TeamStatus.Active, null, Created, Later);
        Assert.Equal(TeamErrors.NotFound, (await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).SetStatusAsync(foreign))).Error);
    }

    [Fact]
    public async Task Search_FiltersBySportStatusAndName_AndPages()
    {
        var (db, organization, _) = await SeedAsync(0);
        await using var context = Context(db);
        var repository = Repository(context);
        await repository.AddAsync(New(organization, "Cóndores", Futbol));
        await repository.AddAsync(Team.CreatePendingApproval(TeamId.New(), organization, new TeamDetails("Búhos", Futbol, null, null, null, [], null), Created).Value);
        await repository.AddAsync(New(organization, "Albatros", Padel));

        var futbol = await repository.SearchAsync(new TeamSearch(organization, Futbol, null, 1, 20));
        var pending = await repository.SearchAsync(new TeamSearch(organization, null, null, 1, 20, [TeamStatus.PendingApproval]));
        var named = await repository.SearchAsync(new TeamSearch(organization, null, "CÓN", 1, 20));
        var paged = await repository.SearchAsync(new TeamSearch(organization, null, null, 2, 1));

        Assert.Equal(["Búhos", "Cóndores"], futbol.Items.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["Búhos"], pending.Items.Select(t => t.Name));
        Assert.Equal(["Cóndores"], named.Items.Select(t => t.Name));
        Assert.Equal((1, 3), (paged.Items.Count, paged.TotalCount));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.SearchAsync(null!));
    }

    [Fact]
    public async Task SearchApproved_FindsActiveApprovedTeamsOfTheSport_IgnoringCaseAndAccents_AndFindByNameUsesTheNormalizedName()
    {
        var (db, organization, _) = await SeedAsync(0);
        await using var context = Context(db);
        var repository = Repository(context);
        var halcones = New(organization, "Los Halcónes", Futbol);
        await repository.AddAsync(halcones);
        await repository.AddAsync(Team.CreatePendingApproval(TeamId.New(), organization, new TeamDetails("Halcones Pend", Futbol, null, null, null, [], null), Created).Value);
        await repository.AddAsync(New(organization, "Halcones Pádel", Padel));
        var retired = New(organization, "Halcones Viejos", Futbol);
        retired.Update(new TeamDetails("Halcones Viejos", Futbol, null, null, null, [], null), false, Later);
        await repository.AddAsync(retired);

        Assert.Equal([halcones.Id], (await repository.SearchApprovedAsync(organization, Futbol, "HALCON", 8)).Select(t => t.Id));
        Assert.Empty(await repository.SearchApprovedAsync(organization, Futbol, " ", 8));
        Assert.Equal(halcones.Id, (await repository.FindByNameAsync(organization, Futbol, "  los halcónes "))!.Id);
        Assert.Null(await repository.FindByNameAsync(organization, Padel, "Los Halcónes"));
    }

    [Fact]
    public async Task Delete_IsRefusedWhileARegistrationIsActive_AndOtherwiseClearsTheRegistrationsTeam()
    {
        var (db, organization, players) = await SeedAsync(2);
        var tournament = Tournament(organization.Value, null);
        await RegistrationTestData.SeedAsync(db, tournament);
        await using var context = Context(db);
        var team = New(organization, "Halcones", Futbol, players);
        await Repository(context).AddAsync(team);
        var registrations = new TournamentRegistrationRepository(context, new NpgsqlDatabaseErrorClassifier(), new TestClock(Created));
        var registration = await registrations.CreateAsync(TeamRequest(tournament.Id, team));

        var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).DeleteAsync(organization, team.Id));
        Assert.Equal(TeamErrors.InUse, refused.Error);
        Assert.False(await Repository(context).DeleteAsync(new OrganizationId(Guid.NewGuid()), team.Id));

        await registrations.TransitionAsync(registration.Version, RegistrationStatus.Cancelled);
        Assert.True(await Repository(context).DeleteAsync(organization, team.Id));
        Assert.False(await Repository(context).DeleteAsync(organization, team.Id));

        var stored = await context.TournamentRegistrations.AsNoTracking().SingleAsync(r => r.Id == registration.Registration.Id.Value);
        Assert.Null(stored.TeamId);
        Assert.Equal(2, await context.TournamentRegistrationParticipants.CountAsync(p => p.RegistrationId == stored.Id));
        Assert.Empty(await context.TeamMembers.Where(m => m.TeamId == team.Id.Value).ToListAsync());
    }

    [Fact]
    public async Task RegistrationStore_StoresTheTeam_ReportsItsSummary_ListsByTeam_AndRefusesASecondActiveRegistration()
    {
        var (db, organization, players) = await SeedAsync(4);
        var tournament = Tournament(organization.Value, null);
        await RegistrationTestData.SeedAsync(db, tournament);
        await using var context = Context(db);
        var team = New(organization, "Halcones", Futbol, players.Take(2).ToList());
        await Repository(context).AddAsync(team);
        var registrations = new TournamentRegistrationRepository(context, new NpgsqlDatabaseErrorClassifier(), new TestClock(Created));

        var created = await registrations.CreateAsync(TeamRequest(tournament.Id, team));

        Assert.Equal(team.Id, created.Registration.TeamId);
        Assert.Equal(new RegisteredTeam(team.Id, "Halcones", 2, TeamStatus.Active), created.Team);
        Assert.Equal(team.Id.Value, (await context.TournamentRegistrations.AsNoTracking().SingleAsync(r => r.Id == created.Registration.Id.Value)).TeamId);
        var again = await Assert.ThrowsAsync<PersistenceConflictException>(() => registrations.CreateAsync(TeamRequest(tournament.Id, team)));
        Assert.Equal(RegistrationErrors.TeamAlreadyRegistered, again.Error);
        Assert.Equal([created.Registration.Id], (await registrations.ListByTeamAsync(organization.Value, team.Id, [RegistrationStatus.Pending])).Select(d => d.Registration.Id));
        Assert.Empty(await registrations.ListByTeamAsync(organization.Value, team.Id, [RegistrationStatus.Confirmed]));
        Assert.Empty(await registrations.ListByTeamAsync(organization.Value, team.Id, []));
        Assert.Equal("Halcones", (await registrations.ListByTournamentAsync(tournament.Id)).Single().Team!.Name);
    }

    private static TeamRepository Repository(ZonarHubDbContext context) => new(context, new NpgsqlDatabaseErrorClassifier());

    private static Team New(OrganizationId organization, string name, SportId sport, IReadOnlyList<PlayerId>? members = null) =>
        Team.Create(TeamId.New(), organization, new TeamDetails(name, sport, null, null, null, members ?? [], null), Created).Value;

    private static RegistrationRequest TeamRequest(Guid tournament, Team team) =>
        RegistrationRequest.Create(
            new TournamentId(tournament), RegistrationSource.Admin, RegistrationStatus.Pending, RegistrationPaymentStatus.NotRequired, null, null, false,
            team.Members.Select((id, index) => new RegistrationParticipant(index + 1, id)).ToList(), team.Id).Value;

    private async Task<(string Db, OrganizationId Organization, IReadOnlyList<PlayerId> Players)> SeedAsync(int players)
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var rows = Enumerable.Range(1, players).Select(n => NewPlayer(organization.Id, n)).ToList();
        foreach (var row in rows)
            row.Email = $"{Guid.NewGuid():N}@example.test";
        if (rows.Count > 0)
            await RegistrationTestData.SeedAsync(db, [.. rows]);
        return (db, new OrganizationId(organization.Id), rows.Select(r => new PlayerId(r.Id)).ToList());
    }
}
