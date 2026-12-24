using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Sports;
using ZonarHub.Domain.Teams;

namespace ZonarHub.Tests.Domain.Teams;

/// <summary>Organization-scoped team of players (S1, S3 of teams).</summary>
public class TeamTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
    private static readonly OrganizationId Organization = new(Guid.Parse("00000000-0000-0000-0000-0000000000b1"));
    private static readonly SportId Futbol = new(Guid.Parse("293aabec-31db-4f5a-9e22-8eb218f4d11a"));
    private static readonly PlayerId Ana = new(Guid.Parse("c1000000-0000-0000-0000-000000000001"));
    private static readonly PlayerId Bea = new(Guid.Parse("c1000000-0000-0000-0000-000000000002"));

    [Fact]
    public void Create_TrimsText_KeepsMemberOrder_AndStartsActiveAndApproved()
    {
        var id = TeamId.New();
        var category = Guid.NewGuid();

        var team = Team.Create(id, Organization, Details("  Los Halcones ", category, " https://img.test/logo.png ", "  notas ", [Bea, Ana], Ana), Now).Value;

        Assert.Equal((id, Organization, Futbol), (team.Id, team.OrganizationId, team.SportId));
        Assert.Equal(("Los Halcones", (Guid?)category, "https://img.test/logo.png", "notas"), (team.Name, team.CategoryId, team.LogoUrl, team.Notes));
        Assert.Equal([Bea, Ana], team.Members);
        Assert.Equal(Ana, team.CaptainPlayerId);
        Assert.True(team.IsActive);
        Assert.Equal((TeamStatus.Active, (DateTime?)null), (team.Status, team.PendingSinceUtc));
        Assert.Equal((Now, Now), (team.CreatedAtUtc, team.UpdatedAtUtc));
    }

    [Fact]
    public void Create_BlankOptionalText_IsStoredAsNull_AndNoMembersIsAllowed()
    {
        var team = Team.Create(TeamId.New(), Organization, Details("Halcones", null, " ", "", [], null), Now).Value;

        Assert.Null(team.LogoUrl);
        Assert.Null(team.Notes);
        Assert.Empty(team.Members);
        Assert.Null(team.CaptainPlayerId);
    }

    public static TheoryData<string, TeamDetails> InvalidDetails()
    {
        var tooMany = Enumerable.Range(1, Team.MaxMembers + 1).Select(_ => PlayerId.New()).ToList();
        return new()
        {
            { "teams.name_required", Details("  ", null, null, null, [Ana], null) },
            { "teams.name_too_long", Details(new string('a', Team.MaxNameLength + 1), null, null, null, [Ana], null) },
            { "teams.field_too_long", Details("Halcones", null, new string('a', Team.MaxLogoUrlLength + 1), null, [Ana], null) },
            { "teams.field_too_long", Details("Halcones", null, null, new string('a', Team.MaxNotesLength + 1), [Ana], null) },
            { "teams.too_many_members", Details("Halcones", null, null, null, tooMany, null) },
            { "teams.invalid_member", Details("Halcones", null, null, null, [Ana, Ana], null) },
            { "teams.invalid_member", Details("Halcones", null, null, null, [new PlayerId(Guid.Empty)], null) },
            { "teams.invalid_captain", Details("Halcones", null, null, null, [Ana], Bea) },
            { "teams.sport_required", Details("Halcones", null, null, null, [Ana], null) with { SportId = new SportId(Guid.Empty) } },
        };
    }

    [Theory]
    [MemberData(nameof(InvalidDetails))]
    public void Create_InvalidDetails_Fail(string code, TeamDetails details)
    {
        var created = Team.Create(TeamId.New(), Organization, details, Now);

        Assert.Equal(code, created.Error.Code);
    }

    [Fact]
    public void Create_WithoutOrganization_Fails()
    {
        var created = Team.Create(TeamId.New(), new OrganizationId(Guid.Empty), Details("Halcones", null, null, null, [Ana], null), Now);

        Assert.Equal("teams.organization_id_required", created.Error.Code);
    }

    [Fact]
    public void CreatePendingApproval_WaitsSinceNow()
    {
        var team = Team.CreatePendingApproval(TeamId.New(), Organization, Details("Halcones", null, null, null, [Ana], null), Now).Value;

        Assert.Equal((TeamStatus.PendingApproval, (DateTime?)Now), (team.Status, team.PendingSinceUtc));
        Assert.Equal("teams.name_required", Team.CreatePendingApproval(TeamId.New(), Organization, Details(" ", null, null, null, [], null), Now).Error.Code);
    }

    [Fact]
    public void Update_ReplacesDetailsAndActivity_KeepsTheStatus_AndChangesNothingWhenInvalid()
    {
        var team = Team.CreatePendingApproval(TeamId.New(), Organization, Details("Halcones", null, null, null, [Ana], Ana), Now).Value;
        var later = Now.AddHours(1);
        var rugby = new SportId(Guid.NewGuid());

        Assert.True(team.Update(Details(" Águilas ", null, null, "x", [Bea], null) with { SportId = rugby }, false, later).IsSuccess);
        Assert.Equal(("Águilas", rugby, "x", false), (team.Name, team.SportId, team.Notes, team.IsActive));
        Assert.Equal([Bea], team.Members);
        Assert.Null(team.CaptainPlayerId);
        Assert.Equal((TeamStatus.PendingApproval, (DateTime?)Now, later), (team.Status, team.PendingSinceUtc, team.UpdatedAtUtc));

        Assert.Equal("teams.invalid_captain", team.Update(Details("Otro", null, null, null, [Ana], Bea), true, later.AddHours(1)).Error.Code);
        Assert.Equal(("Águilas", false, later), (team.Name, team.IsActive, team.UpdatedAtUtc));
    }

    [Fact]
    public void Approve_PendingOrRejected_BecomesActive_AndAnActiveTeamIsUnchanged()
    {
        var pending = Team.CreatePendingApproval(TeamId.New(), Organization, Details("Halcones", null, null, null, [Ana], null), Now).Value;
        var later = Now.AddHours(1);

        Assert.True(pending.Approve(later).IsSuccess);
        Assert.Equal((TeamStatus.Active, (DateTime?)null, later), (pending.Status, pending.PendingSinceUtc, pending.UpdatedAtUtc));

        Assert.True(pending.Approve(later.AddHours(1)).IsSuccess);
        Assert.Equal(later, pending.UpdatedAtUtc);
    }

    [Fact]
    public void Reject_PendingTeam_BecomesRejected_ARejectedOneIsUnchanged_AndAnActiveOneIsRefused()
    {
        var team = Team.CreatePendingApproval(TeamId.New(), Organization, Details("Halcones", null, null, null, [Ana], null), Now).Value;
        var later = Now.AddHours(1);

        Assert.True(team.Reject(later).IsSuccess);
        Assert.Equal((TeamStatus.Rejected, (DateTime?)null, later), (team.Status, team.PendingSinceUtc, team.UpdatedAtUtc));
        Assert.True(team.Reject(later.AddHours(1)).IsSuccess);
        Assert.Equal(later, team.UpdatedAtUtc);

        var active = Team.Create(TeamId.New(), Organization, Details("Halcones", null, null, null, [Ana], null), Now).Value;
        Assert.Equal("teams.invalid_status_transition", active.Reject(later).Error.Code);
        Assert.Equal(TeamStatus.Active, active.Status);
    }

    [Theory]
    [InlineData("  Los Halcones ", "los halcones")]
    [InlineData("ÁGUILAS", "águilas")]
    public void NormalizeName_TrimsAndLowercases(string name, string normalized) =>
        Assert.Equal(normalized, Team.NormalizeName(name));

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(1, 50, true)]
    [InlineData(5, 5, true)]
    [InlineData(null, 11, true)]
    [InlineData(0, null, false)]
    [InlineData(null, 51, false)]
    [InlineData(6, 5, false)]
    public void TeamSize_IsValid_ChecksTheRangeAndOrder(int? min, int? max, bool valid) =>
        Assert.Equal(valid, TeamSize.IsValid(min, max));

    [Theory]
    [InlineData(null, null, 0, true)]
    [InlineData(5, 7, 5, true)]
    [InlineData(5, 7, 7, true)]
    [InlineData(5, 7, 4, false)]
    [InlineData(5, 7, 8, false)]
    [InlineData(null, 7, 1, true)]
    public void TeamSize_Allows_TheMemberCountInsideTheBounds(int? min, int? max, int count, bool allowed) =>
        Assert.Equal(allowed, TeamSize.Allows(min, max, count));

    private static TeamDetails Details(string name, Guid? category, string? logoUrl, string? notes, IReadOnlyList<PlayerId> members, PlayerId? captain) =>
        new(name, Futbol, category, logoUrl, notes, members, captain);
}
