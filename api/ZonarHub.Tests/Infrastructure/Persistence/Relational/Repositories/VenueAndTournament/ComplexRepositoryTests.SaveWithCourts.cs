using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Complexes.SaveWithCourts;
using ZonarHub.Domain.Common;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// <see cref="ComplexRepository.SaveWithCourtsAsync"/>: every case of the former SQL test
/// <c>complex_courts_atomic.sql</c> plus each refusal of the former <c>save_complex_with_courts</c> function. Refusals
/// raise <see cref="ComplexAggregateErrors.Invalid"/>, unique and foreign key violations
/// <see cref="ComplexAggregateErrors.Conflict"/>, and nothing of a failed save is stored or left tracked.
/// </summary>
public sealed partial class ComplexRepositoryTests
{
    private static readonly DateTime Later = VenueData.Now.AddHours(5);

    [Fact]
    public async Task SaveWithCourts_NewComplex_StoresComplexCourtsAndSports_AndReturnsIdsInRequestOrder()
    {
        var scenario = await InitialAsync();

        Assert.Equal(scenario.ComplexId, scenario.Saved.ComplexId);
        Assert.Equal(2, scenario.Saved.CourtCount);
        Assert.Equal([scenario.First, scenario.Second], scenario.Saved.CourtIds);
        await using var verify = VenueData.Context(scenario.Connection);
        var complex = await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId);
        Assert.Equal(("Original", "Street", true), (complex.Name, complex.Address, complex.IsActive));
        Assert.Equal((VenueData.Now, VenueData.Now), (complex.CreatedAtUtc, complex.UpdatedAtUtc));
        var second = await verify.Courts.SingleAsync(c => c.Id == scenario.Second);
        Assert.Equal(("Second", true, true, "clay", VenueData.Now), (second.Name, second.IsActive, second.IsIndoor, second.SurfaceType, second.CreatedAtUtc));
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.Second));
    }

    [Fact]
    public async Task SaveWithCourts_InvalidSportAfterEarlierWrites_RaisesConflict_AndRollsBackEverything()
    {
        var scenario = await InitialAsync();
        var third = Guid.NewGuid();

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, "Changed",
            [Court(third, "Third"), Court(Guid.NewGuid(), "Invalid", [Guid.NewGuid()])]));

        Assert.Equal(ComplexAggregateErrors.Conflict, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal("Original", (await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId)).Name);
        Assert.False(await verify.Courts.AnyAsync(c => c.Id == third));
    }

    [Fact]
    public async Task SaveWithCourts_ListedDeletion_RemovesTheCourtAndItsSports_AndKeepsOmittedCourts()
    {
        var scenario = await InitialAsync();

        var saved = await SaveAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, deletes: [scenario.First]));

        Assert.Equal(1, saved.CourtCount);
        Assert.Empty(saved.CourtIds);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.False(await verify.Courts.AnyAsync(c => c.Id == scenario.First));
        Assert.Empty(await SportsOfAsync(verify, scenario.First));
        Assert.True((await verify.Courts.SingleAsync(c => c.Id == scenario.Second)).IsIndoor);
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.Second));
    }

    [Fact]
    public async Task SaveWithCourts_EditedCourtWithSports_ReplacesThem_WhileNullSportsKeepThem()
    {
        var scenario = await InitialAsync();

        await SaveAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId,
            courts: [Court(scenario.Second, "Second", [VenueData.TenisSportId]), Court(scenario.First, "First", sports: null)]));

        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal([VenueData.TenisSportId], await SportsOfAsync(verify, scenario.Second));
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.First));
        var second = await verify.Courts.SingleAsync(c => c.Id == scenario.Second);
        Assert.Equal((false, (string?)null), (second.IsIndoor, second.SurfaceType));
    }

    [Fact]
    public async Task SaveWithCourts_SportsAddedToExistingOnes_KeepTheExistingLink()
    {
        var scenario = await InitialAsync();

        await SaveAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId,
            courts: [Court(scenario.First, "First", [VenueData.TenisSportId, VenueData.PadelSportId])]));

        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal(
            new[] { VenueData.PadelSportId, VenueData.TenisSportId }.Order(),
            (await SportsOfAsync(verify, scenario.First)).Order());
    }

    [Fact]
    public async Task SaveWithCourts_EmptySports_ClearTheCourtsSports_WhileNullSportsKeepThem()
    {
        var scenario = await InitialAsync();

        await SaveAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId,
            courts: [Court(scenario.First, "First", []), Court(scenario.Second, "Second", sports: null)]));

        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Empty(await SportsOfAsync(verify, scenario.First));
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.Second));
    }

    [Fact]
    public async Task SaveWithCourts_WithoutIds_GeneratesDistinctComplexAndCourtIds()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);

        var saved = await SaveAsync(connection, Aggregate(
            null, organization.Id, "Generated",
            [Court(null, "Generated court", [VenueData.PadelSportId]), Court(null, "Another court")]));

        Assert.NotEqual(Guid.Empty, saved.ComplexId);
        Assert.Equal(2, saved.CourtCount);
        Assert.Equal(2, saved.CourtIds.Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, saved.CourtIds);
        await using var verify = VenueData.Context(connection);
        Assert.Equal(
            saved.CourtIds.Order(),
            (await verify.Courts.Where(c => c.ComplexId == saved.ComplexId).Select(c => c.Id).ToListAsync()).Order());
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, saved.CourtIds[0]));
    }

    [Fact]
    public async Task SaveWithCourts_InvalidSportOfANewCourt_RollsBackTheEditedCourtAndComplex()
    {
        var scenario = await InitialAsync();

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, "Changed",
            [Court(scenario.Second, "Updated", []), Court(null, "New", [Guid.NewGuid()])]));

        Assert.Equal(ComplexAggregateErrors.Conflict, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal("Second", (await verify.Courts.SingleAsync(c => c.Id == scenario.Second)).Name);
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.Second));
        Assert.Equal("Original", (await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId)).Name);
    }

    [Fact]
    public async Task SaveWithCourts_CourtOfAnotherComplex_IsRefused_AndNeitherOwnerChanges()
    {
        var scenario = await InitialAsync();
        var foreign = await SaveAsync(scenario.Connection, Aggregate(
            null, scenario.OrganizationId, "Other", [Court(null, "Foreign")]));

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, "Changed", [Court(foreign.CourtIds[0], "Stolen")]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal("Original", (await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId)).Name);
        var court = await verify.Courts.SingleAsync(c => c.Id == foreign.CourtIds[0]);
        Assert.Equal((foreign.ComplexId, "Foreign"), (court.ComplexId, court.Name));
    }

    [Fact]
    public async Task SaveWithCourts_ComplexOfAnotherOrganization_IsRefused_AndTheOwnerKeepsIt()
    {
        var connection = await DatabaseAsync();
        var alpha = await VenueData.OrganizationAsync(connection);
        var beta = await VenueData.OrganizationAsync(connection);
        var betaComplex = VenueData.Complex(beta.Id, "Beta complex");
        var betaCourt = VenueData.Court(betaComplex.Id, "Beta court");
        await VenueData.StoreAsync(connection, betaComplex, betaCourt);

        var refusal = await FailedRefusalAsync(connection, Aggregate(betaComplex.Id, alpha.Id, "Stolen"));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(connection);
        var complex = await verify.Complexes.SingleAsync(c => c.Id == betaComplex.Id);
        Assert.Equal((beta.Id, "Beta complex"), (complex.OrganizationId, complex.Name));
        Assert.Equal("Beta court", (await verify.Courts.SingleAsync(c => c.Id == betaCourt.Id)).Name);
    }

    [Fact]
    public async Task SaveWithCourts_DuplicateCourtIds_AreRefused()
    {
        var scenario = await InitialAsync();

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId,
            courts: [Court(scenario.Second, "One"), Court(scenario.Second, "Two")]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
    }

    [Fact]
    public async Task SaveWithCourts_CourtBothSavedAndDeleted_IsRefused()
    {
        var scenario = await InitialAsync();

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, courts: [Court(scenario.Second, "One")], deletes: [scenario.Second]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal("Second", (await verify.Courts.SingleAsync(c => c.Id == scenario.Second)).Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveWithCourts_UnknownOrganization_IsRefused(bool emptyId)
    {
        var connection = await DatabaseAsync();
        var complexId = Guid.NewGuid();

        var refusal = await FailedRefusalAsync(connection, Aggregate(complexId, emptyId ? Guid.Empty : Guid.NewGuid()));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(connection);
        Assert.False(await verify.Complexes.AnyAsync(c => c.Id == complexId));
    }

    [Theory]
    [InlineData("courts")]
    [InlineData("deletes")]
    public async Task SaveWithCourts_MissingCourtsOrDeletions_IsRefused(string missing)
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var data = Aggregate(null, organization.Id) with
        {
            Courts = missing == "courts" ? null! : [],
            DeleteCourtIds = missing == "deletes" ? null! : [],
        };

        Assert.Equal(ComplexAggregateErrors.Invalid, await FailedRefusalAsync(connection, data));
    }

    [Theory]
    [InlineData(" ", "Street")]
    [InlineData("Venue", "")]
    [InlineData(null, "Street")]
    [InlineData("Venue", null)]
    public async Task SaveWithCourts_BlankComplexNameOrAddress_IsRefused(string? name, string? address)
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var data = Aggregate(null, organization.Id) with { Name = name!, Address = address! };

        Assert.Equal(ComplexAggregateErrors.Invalid, await FailedRefusalAsync(connection, data));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate")]
    public async Task SaveWithCourts_EmptyOrDuplicateDeletionIds_AreRefused(string kind)
    {
        var scenario = await InitialAsync();
        Guid[] deletes = kind == "empty" ? [Guid.Empty] : [scenario.First, scenario.First];

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, deletes: deletes));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.True(await verify.Courts.AnyAsync(c => c.Id == scenario.First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveWithCourts_CourtWithoutName_IsRefused(bool nullCourt)
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        SaveCourtData court = nullCourt ? null! : Court(null, "  ");

        var refusal = await FailedRefusalAsync(connection, Aggregate(null, organization.Id, courts: [Court(null, "Fine"), court]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate")]
    public async Task SaveWithCourts_EmptyOrDuplicateSportIds_AreRefused(string kind)
    {
        var scenario = await InitialAsync();
        Guid[] sports = kind == "empty" ? [Guid.Empty] : [VenueData.TenisSportId, VenueData.TenisSportId];

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, courts: [Court(scenario.First, "First", sports)]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.Equal([VenueData.PadelSportId], await SportsOfAsync(verify, scenario.First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveWithCourts_DeletionOutsideTheComplex_IsRefusedAfterTheCourtWrites_AndStoresNothing(bool unknownCourt)
    {
        var scenario = await InitialAsync();
        var other = await SaveAsync(scenario.Connection, Aggregate(null, scenario.OrganizationId, "Other", [Court(null, "Other court")]));
        var newCourt = Guid.NewGuid();

        var refusal = await FailedRefusalAsync(scenario.Connection, Aggregate(
            scenario.ComplexId, scenario.OrganizationId, "Changed",
            [Court(newCourt, "New")], [unknownCourt ? Guid.NewGuid() : other.CourtIds[0]]));

        Assert.Equal(ComplexAggregateErrors.Invalid, refusal);
        await using var verify = VenueData.Context(scenario.Connection);
        Assert.False(await verify.Courts.AnyAsync(c => c.Id == newCourt));
        Assert.True(await verify.Courts.AnyAsync(c => c.Id == other.CourtIds[0]));
        Assert.Equal("Original", (await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId)).Name);
    }

    [Fact]
    public async Task SaveWithCourts_ExistingComplex_OverwritesItsFieldsAndUpdateTime_KeepingCreationTime()
    {
        var scenario = await InitialAsync();
        var data = new SaveComplexWithCourtsData(
            scenario.ComplexId, scenario.OrganizationId, " Renamed ", " Avenue ", "key-1", "loc", "desc", 5, 6,
            "logo", "cover", "layout", false, [], []);
        await using (var context = VenueData.Context(scenario.Connection))
        {
            await Repository(context, Later).SaveWithCourtsAsync(data);
        }

        await using var verify = VenueData.Context(scenario.Connection);
        var stored = await verify.Complexes.SingleAsync(c => c.Id == scenario.ComplexId);
        Assert.Equal(
            ("Renamed", "Avenue", "key-1", "loc", "desc", 5, 6, "logo", "cover", "layout", false),
            (stored.Name, stored.Address, stored.Key, stored.Location, stored.Description, stored.SortOrder,
                stored.Preponderance, stored.LogoImagePath, stored.CoverImagePath, stored.LayoutDiagramPath, stored.IsActive));
        Assert.Equal((VenueData.Now, Later), (stored.CreatedAtUtc, stored.UpdatedAtUtc));
    }

    [Fact]
    public async Task SaveWithCourts_KeyTakenInTheOrganization_RaisesConflict()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        await VenueData.StoreAsync(connection, VenueData.Complex(organization.Id, "Taken", key: "taken"));
        var complexId = Guid.NewGuid();

        var refusal = await FailedRefusalAsync(connection, Aggregate(complexId, organization.Id, key: "taken"));

        Assert.Equal(ComplexAggregateErrors.Conflict, refusal);
        await using var verify = VenueData.Context(connection);
        Assert.False(await verify.Complexes.AnyAsync(c => c.Id == complexId));
    }

    [Fact]
    public async Task SaveWithCourts_AnotherStoreFailure_IsNotMappedToARefusal()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        await using var context = VenueData.Context(connection);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => Repository(context).SaveWithCourtsAsync(Aggregate(null, organization.Id, new string('n', 201))));

        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SaveWithCourts_DetachesOnlyWhatItLoaded_KeepingRowsTrackedBeforeIt()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        await using var context = VenueData.Context(connection);
        var tracked = await context.Organizations.SingleAsync(o => o.Id == organization.Id);

        await Repository(context).SaveWithCourtsAsync(Aggregate(null, organization.Id, courts: [Court(null, "Court")]));

        Assert.Same(tracked, Assert.Single(context.ChangeTracker.Entries()).Entity);
    }

    private async Task<Scenario> InitialAsync()
    {
        var connection = await DatabaseAsync();
        var organization = await VenueData.OrganizationAsync(connection);
        var complexId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var saved = await SaveAsync(connection, Aggregate(
            complexId, organization.Id, " Original ",
            [Court(first, "First", [VenueData.PadelSportId]),
             new SaveCourtData(second, " Second ", true, "clay", true, [VenueData.PadelSportId])]));

        return new Scenario(connection, organization.Id, complexId, first, second, saved);
    }

    private static async Task<SavedComplexWithCourtsData> SaveAsync(string connection, SaveComplexWithCourtsData data)
    {
        await using var context = VenueData.Context(connection);
        var saved = await Repository(context).SaveWithCourtsAsync(data);
        Assert.Empty(context.ChangeTracker.Entries());
        return saved;
    }

    private static async Task<Error> FailedRefusalAsync(string connection, SaveComplexWithCourtsData data)
    {
        await using var context = VenueData.Context(connection);
        var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).SaveWithCourtsAsync(data));
        Assert.Empty(context.ChangeTracker.Entries());
        return refused.Error;
    }

    private static Task<List<Guid>> SportsOfAsync(ZonarHubDbContext context, Guid courtId) =>
        context.CourtSports.Where(link => link.CourtId == courtId).Select(link => link.SportId).ToListAsync();

    private static ComplexRepository Repository(ZonarHubDbContext context, DateTime now) =>
        new(context, VenueData.Classifier, new VenueData.FixedClock(now));

    private static SaveComplexWithCourtsData Aggregate(
        Guid? complexId,
        Guid organizationId,
        string name = "Original",
        IReadOnlyList<SaveCourtData>? courts = null,
        IReadOnlyList<Guid>? deletes = null,
        string? key = null) =>
        new(complexId, organizationId, name, "Street", key, null, null, 0, 0, null, null, null, true, courts ?? [], deletes ?? []);

    private static SaveCourtData Court(Guid? id, string name, IReadOnlyList<Guid>? sports = null) =>
        new(id, name, true, null, false, sports);

    private sealed record Scenario(
        string Connection,
        Guid OrganizationId,
        Guid ComplexId,
        Guid First,
        Guid Second,
        SavedComplexWithCourtsData Saved);
}
