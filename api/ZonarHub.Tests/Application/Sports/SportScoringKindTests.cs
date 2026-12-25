using ZonarHub.Application.Features.Organizations.Create;
using ZonarHub.Application.Features.OrganizationSports.Get;
using ZonarHub.Application.Features.Sports.Create;
using ZonarHub.Application.Features.Sports.GetById;
using ZonarHub.Application.Features.Sports.Update;
using ZonarHub.Application.Features.TenantSports.Get;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Draws.Results;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Sports;
using ZonarHub.Tests.Application.Organizations;
using ZonarHub.Tests.Application.TenantSports;

namespace ZonarHub.Tests.Application.Sports;

/// <summary>The sport's scoring kind (S3): <c>sets</c> by default or <c>goals</c>, exposed by every sport DTO.</summary>
public class SportScoringKindTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    private static CreateSportCommand Create(string key, string? scoringKind) =>
        new(key, key, "⚽", SportIconSource.Unicode, [Guid.NewGuid()], 1, scoringKind);

    private static UpdateSportCommand Update(Guid id, string? scoringKind) =>
        new(id, "Futbol 5", "⚽", SportIconSource.Unicode, [Guid.NewGuid()], 2, true, scoringKind);

    [Theory]
    [InlineData(null, "sets")]
    [InlineData("sets", "sets")]
    [InlineData("goals", "goals")]
    public async Task Create_StoresTheScoringKind_SetsByDefault(string? sent, string expected)
    {
        var h = new SportsTestHarness(Now);

        var created = await h.Create.Handle(Create("futbol", sent), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(expected, created.Value.ScoringKind);
        Assert.Equal(expected, (await h.GetById.Handle(new GetSportByIdQuery(created.Value.Id), CancellationToken.None)).Value.ScoringKind);
    }

    [Theory]
    [InlineData("points")]
    [InlineData("Goals")]
    [InlineData("")]
    public async Task Create_UnknownScoringKind_IsAValidationErrorAndStoresNothing(string sent)
    {
        var h = new SportsTestHarness(Now);

        var created = await h.Create.Handle(Create("futbol", sent), CancellationToken.None);

        Assert.True(created.IsFailure);
        Assert.Equal(("sports.invalid_scoring_kind", "sports.errors.invalid_scoring_kind", ErrorType.Validation),
            (created.Error.Code, created.Error.MessageKey, created.Error.Type));
        Assert.Empty(h.Store.Data);
    }

    [Fact]
    public async Task Update_ChangesTheScoringKind_AndKeepsItWhenAbsent()
    {
        var h = new SportsTestHarness(Now);
        var created = (await h.Create.Handle(Create("futbol", null), CancellationToken.None)).Value;

        var goals = await h.Update.Handle(Update(created.Id, "goals"), CancellationToken.None);
        var kept = await h.Update.Handle(Update(created.Id, null), CancellationToken.None);

        Assert.Equal("goals", goals.Value.ScoringKind);
        Assert.Equal("goals", kept.Value.ScoringKind);
        Assert.Equal("Futbol 5", kept.Value.Name);
    }

    [Fact]
    public async Task Update_UnknownScoringKind_IsAValidationErrorAndChangesNothing()
    {
        var h = new SportsTestHarness(Now);
        var created = (await h.Create.Handle(Create("futbol", "goals"), CancellationToken.None)).Value;

        var updated = await h.Update.Handle(Update(created.Id, "points"), CancellationToken.None);

        Assert.Equal("sports.invalid_scoring_kind", updated.Error.Code);
        var stored = (await h.GetById.Handle(new GetSportByIdQuery(created.Id), CancellationToken.None)).Value;
        Assert.Equal(("futbol", "goals", 1), (stored.Name, stored.ScoringKind, stored.SortOrder));
    }

    [Fact]
    public void Domain_RejectsAnUndefinedScoringKind_AndReconstitutesSetsByDefault()
    {
        var created = Sport.Create(SportId.New(), "Futbol", "futbol", "⚽", SportIconSource.Unicode, [Guid.NewGuid()], 1, Now, (ScoringKind)7);
        var sport = Sport.Reconstitute(SportId.New(), "Padel", "padel", "padel", SportIconSource.Svg, null, 1, true, Now, Now);

        Assert.Equal(SportErrors.InvalidScoringKind, created.Error);
        Assert.Equal(ScoringKind.Sets, sport.ScoringKind);
        Assert.Equal(SportErrors.InvalidScoringKind, sport.Update("Padel", "padel", SportIconSource.Svg, [Guid.NewGuid()], 1, true, Now, (ScoringKind)0).Error);
        Assert.Equal(ScoringKind.Sets, sport.ScoringKind);
    }

    [Fact]
    public async Task OrganizationAndTenantSportLists_CarryTheScoringKind()
    {
        var organizations = new OrganizationsTestHarness(Now);
        var tenantId = Guid.NewGuid();
        var org = await organizations.CreateOrg.Handle(
            new CreateOrganizationCommand(tenantId, "Club A", null, null, OrganizationType.Circuito, null, Guid.NewGuid()),
            CancellationToken.None);
        await organizations.CreateSport.Handle(Create("futbol", "goals"), CancellationToken.None);
        await organizations.CreateSport.Handle(Create("padel", null), CancellationToken.None);
        var tenants = new TenantSportsTestHarness(Now);
        await tenants.CreateSport.Handle(Create("rugby", "goals"), CancellationToken.None);

        var orgSports = await organizations.GetOrgSports.Handle(new GetOrganizationSportsQuery(org.Value.Id, tenantId), CancellationToken.None);
        var tenantSports = await tenants.GetTenantSports.Handle(new GetTenantSportsQuery(tenantId, tenantId), CancellationToken.None);

        Assert.Equal(
            [("futbol", "goals"), ("padel", "sets")],
            orgSports.Value.Items.Select(item => (item.Key, item.ScoringKind)).Order());
        Assert.Equal(("rugby", "goals"), tenantSports.Value.Items.Select(item => (item.Key, item.ScoringKind)).Single());
    }
}
