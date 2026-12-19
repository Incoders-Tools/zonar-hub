using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations.RegistrationTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core eligibility profiles (D1): the former <c>save_tournament_eligibility_profile</c> (insert or same-organization
/// replace, every slot replaced, lowercase <c>name_normalized</c>), the tournament's profile column and the restricted delete.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class EligibilityProfileRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime Replaced = new(2026, 11, 10, 13, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Save_Inserts_WithSlotsInOrder_AndTheLowercaseName()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var profile = Profile(organization, "Damas 4ta",
            new EligibilitySlot(2, Female, null, 18, null, null, true),
            new EligibilitySlot(1, null, Fourth, null, 45, "Player 1", false));
        await using var context = Context(db);

        var saved = await Repository(context).SaveAsync(profile);

        Assert.Equal((profile.Id, organization, "Damas 4ta", "Pairs"), (saved.Id, saved.OrganizationId, saved.Name, saved.Description));
        Assert.True(saved.IsActive);
        Assert.Equal(
            [new EligibilitySlot(1, null, Fourth, null, 45, "Player 1", false), new EligibilitySlot(2, Female, null, 18, null, null, true)],
            saved.Slots);
        Assert.Equal((Created, Created), (saved.CreatedAtUtc, saved.UpdatedAtUtc));
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal("damas 4ta", (await context.EligibilityProfiles.AsNoTracking().SingleAsync(p => p.Id == profile.Id.Value)).NameNormalized);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repository(context).SaveAsync(null!));
    }

    [Fact]
    public async Task Save_Replace_KeepsIdAndCreation_AndReplacesEverySlot()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var profile = Profile(organization, "Damas 4ta",
            new EligibilitySlot(1, null, null, null, null, "Player 1", false), new EligibilitySlot(2, Female, null, 18, null, null, true));
        await using var context = Context(db);
        await Repository(context).SaveAsync(profile);
        var replacement = EligibilityProfile.Reconstitute(profile.Id, organization, "Damas 4ta+", "desc", false,
            [new EligibilitySlot(1, null, null, null, null, null, true)], Replaced, Replaced);

        var saved = await Repository(context).SaveAsync(replacement);

        Assert.Equal(("Damas 4ta+", "desc"), (saved.Name, saved.Description));
        Assert.False(saved.IsActive);
        Assert.Equal([new EligibilitySlot(1, null, null, null, null, null, true)], saved.Slots);
        Assert.Equal((Created, Replaced), (saved.CreatedAtUtc, saved.UpdatedAtUtc));
        Assert.Equal(1, await context.EligibilityProfileSlots.CountAsync(s => s.ProfileId == profile.Id.Value));
        Assert.Equal("damas 4ta+", (await context.EligibilityProfiles.AsNoTracking().SingleAsync(p => p.Id == profile.Id.Value)).NameNormalized);
    }

    [Fact]
    public async Task Save_ProfileOfAnotherOrganization_IsNotFound_AndUnchanged()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var owner = new OrganizationId((await OrganizationAsync(db)).Id);
        var thief = new OrganizationId((await OrganizationAsync(db)).Id);
        var profile = Profile(owner, "Damas 4ta+", new EligibilitySlot(1, null, null, null, null, null, true));
        await using var context = Context(db);
        await Repository(context).SaveAsync(profile);
        var stolen = EligibilityProfile.Reconstitute(profile.Id, thief, "Stolen", null, true, [], Replaced, Replaced);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).SaveAsync(stolen));

        Assert.Same(EligibilityProfileErrors.NotFound, error.Error);
        Assert.Empty(context.ChangeTracker.Entries());
        var stored = (await Repository(context).GetByIdAsync(owner, profile.Id))!;
        Assert.Equal(("Damas 4ta+", 1, Created), (stored.Name, stored.Slots.Count, stored.UpdatedAtUtc));
    }

    [Fact]
    public async Task Save_NameTakenInTheOrganization_AnyCase_IsNameTaken()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var other = new OrganizationId((await OrganizationAsync(db)).Id);
        await using var context = Context(db);
        await Repository(context).SaveAsync(Profile(organization, "Damas 4ta+", new EligibilitySlot(1, null, null, null, null, null, true)));
        var duplicate = Profile(organization, "DAMAS 4TA+", new EligibilitySlot(1, null, null, null, null, null, true));

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).SaveAsync(duplicate));
        var elsewhere = await Repository(context).SaveAsync(Profile(other, "DAMAS 4TA+", new EligibilitySlot(1, null, null, null, null, null, true)));

        Assert.Same(EligibilityProfileErrors.NameTaken, error.Error);
        Assert.Null(await Repository(context).GetByIdAsync(organization, duplicate.Id));
        Assert.Equal(0, await context.EligibilityProfileSlots.CountAsync(s => s.ProfileId == duplicate.Id.Value));
        Assert.Equal("DAMAS 4TA+", elsewhere.Name);
    }

    [Fact]
    public async Task Save_OtherFailures_KeepTheProviderException_AndWriteNothing()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var profile = Profile(organization, "Unknown gender", new EligibilitySlot(1, Guid.NewGuid(), null, null, null, null, true));
        await using var context = Context(db);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => Repository(context).SaveAsync(profile));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ((PostgresException)error.InnerException!).SqlState);
        Assert.Null(await Repository(context).GetByIdAsync(organization, profile.Id));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task List_IsTheOrganizationsProfilesByName_WithSlotsInOrder()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var other = new OrganizationId((await OrganizationAsync(db)).Id);
        await using var context = Context(db);
        var repository = Repository(context);
        var zeta = await repository.SaveAsync(Profile(organization, "Zeta", new EligibilitySlot(1, null, null, null, null, null, true)));
        var alpha = await repository.SaveAsync(Profile(organization, "Alpha",
            new EligibilitySlot(3, null, null, null, null, null, true), new EligibilitySlot(1, null, null, null, null, null, true)));
        await repository.SaveAsync(Profile(other, "Beta", new EligibilitySlot(1, null, null, null, null, null, true)));

        var profiles = await repository.ListByOrganizationAsync(organization);

        Assert.Equal([alpha.Id, zeta.Id], profiles.Select(p => p.Id));
        Assert.Equal([1, 3], profiles[0].Slots.Select(s => s.SlotNumber));
        Assert.Empty(await repository.ListByOrganizationAsync(new OrganizationId(Guid.NewGuid())));
    }

    [Fact]
    public async Task GetById_IsScopedToTheOrganization_AndMissingIsNull()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var other = new OrganizationId((await OrganizationAsync(db)).Id);
        await using var context = Context(db);
        var saved = await Repository(context).SaveAsync(Profile(organization, "P", new EligibilitySlot(1, null, null, null, null, null, true)));

        Assert.Equal(saved.Id, (await Repository(context).GetByIdAsync(organization, saved.Id))!.Id);
        Assert.Null(await Repository(context).GetByIdAsync(other, saved.Id));
        Assert.Null(await Repository(context).GetByIdAsync(organization, new EligibilityProfileId(Guid.NewGuid())));
    }

    [Fact]
    public async Task TournamentProfileId_IsReadAndWrittenAlone_AndNullClearsIt()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var tournament = Tournament(organization.Id, 8);
        await SeedAsync(db, tournament);
        await using var context = Context(db);
        var repository = Repository(context);
        var profile = await repository.SaveAsync(Profile(new OrganizationId(organization.Id), "P", new EligibilitySlot(1, null, null, null, null, null, true)));

        Assert.Null(await repository.GetTournamentProfileIdAsync(tournament.Id));
        Assert.True(await repository.SetTournamentProfileIdAsync(tournament.Id, profile.Id));
        Assert.Equal(profile.Id, await repository.GetTournamentProfileIdAsync(tournament.Id));
        var stored = await context.Tournaments.AsNoTracking().SingleAsync(t => t.Id == tournament.Id);
        Assert.Equal((tournament.Name, tournament.MaxPairs, tournament.UpdatedAtUtc), (stored.Name, stored.MaxPairs, stored.UpdatedAtUtc));
        Assert.True(await repository.SetTournamentProfileIdAsync(tournament.Id, null));
        Assert.Null(await repository.GetTournamentProfileIdAsync(tournament.Id));
        Assert.False(await repository.SetTournamentProfileIdAsync(Guid.NewGuid(), profile.Id));
        Assert.Null(await repository.GetTournamentProfileIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task SetTournamentProfileId_MissingProfile_IsNotFound_AndUnchanged()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var tournament = Tournament(organization.Id, null);
        await SeedAsync(db, tournament);
        await using var context = Context(db);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => Repository(context).SetTournamentProfileIdAsync(tournament.Id, new EligibilityProfileId(Guid.NewGuid())));

        Assert.Same(EligibilityProfileErrors.NotFound, error.Error);
        Assert.Null(await Repository(context).GetTournamentProfileIdAsync(tournament.Id));
    }

    [Fact]
    public async Task SetTournamentProfileId_OtherFailures_KeepTheProviderException()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        await using var context = Context(db);
        await ExecuteAsync(db, "CREATE FUNCTION refuse_profile() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$");
        await ExecuteAsync(db, "CREATE TRIGGER refuse_profile BEFORE UPDATE ON tournaments FOR EACH ROW EXECUTE FUNCTION refuse_profile()");
        var organization = await OrganizationAsync(db);
        var tournament = Tournament(organization.Id, null);
        await SeedAsync(db, tournament);
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => Repository(context).SetTournamentProfileIdAsync(tournament.Id, null));
        }
        finally
        {
            await ExecuteAsync(db, "DROP TRIGGER refuse_profile ON tournaments");
        }
    }

    [Fact]
    public async Task Delete_RemovesTheOrganizationsProfileWithItsSlots_AndReportsWhetherOneWent()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        var other = new OrganizationId((await OrganizationAsync(db)).Id);
        await using var context = Context(db);
        var saved = await Repository(context).SaveAsync(Profile(organization, "P", new EligibilitySlot(1, null, null, null, null, null, true)));

        Assert.False(await Repository(context).DeleteAsync(other, saved.Id));
        Assert.True(await Repository(context).DeleteAsync(organization, saved.Id));
        Assert.False(await Repository(context).DeleteAsync(organization, saved.Id));
        Assert.Equal(0, await context.EligibilityProfileSlots.CountAsync(s => s.ProfileId == saved.Id.Value));
    }

    [Fact]
    public async Task Delete_ProfileUsedByATournament_IsInUse_UntilTheTournamentDropsIt()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var tournament = Tournament(organization.Id, null);
        await SeedAsync(db, tournament);
        var org = new OrganizationId(organization.Id);
        await using var context = Context(db);
        var repository = Repository(context);
        var saved = await repository.SaveAsync(Profile(org, "P", new EligibilitySlot(1, null, null, null, null, null, true)));
        await repository.SetTournamentProfileIdAsync(tournament.Id, saved.Id);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.DeleteAsync(org, saved.Id));

        Assert.Same(EligibilityProfileErrors.InUse, error.Error);
        Assert.NotNull(await repository.GetByIdAsync(org, saved.Id));
        await repository.SetTournamentProfileIdAsync(tournament.Id, null);
        Assert.True(await repository.DeleteAsync(org, saved.Id));
    }

    [Fact]
    public async Task Delete_OtherFailures_KeepTheProviderException()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = new OrganizationId((await OrganizationAsync(db)).Id);
        await using var context = Context(db);
        var saved = await Repository(context).SaveAsync(Profile(organization, "Guarded", new EligibilitySlot(1, null, null, null, null, null, true)));
        await ExecuteAsync(db, "CREATE FUNCTION refuse_delete() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$");
        await ExecuteAsync(db, "CREATE TRIGGER refuse_delete BEFORE DELETE ON tournament_eligibility_profiles FOR EACH ROW EXECUTE FUNCTION refuse_delete()");
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => Repository(context).DeleteAsync(organization, saved.Id));
        }
        finally
        {
            await ExecuteAsync(db, "DROP TRIGGER refuse_delete ON tournament_eligibility_profiles");
        }
    }

    private static EligibilityProfileRepository Repository(ZonarHubDbContext context) => new(context, new NpgsqlDatabaseErrorClassifier());

    private static EligibilityProfile Profile(OrganizationId organization, string name, params EligibilitySlot[] slots) =>
        EligibilityProfile.Reconstitute(new EligibilityProfileId(Guid.NewGuid()), organization, name, "Pairs", true, slots, Created, Created);
}
