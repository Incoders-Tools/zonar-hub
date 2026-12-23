using ZonarHub.Domain.Registrations;

namespace ZonarHub.Tests.Domain.Registrations;

/// <summary>
/// Seed ranks of confirmed registrations (S1 of <c>public-registrations.md</c>): only confirmed registrations of the
/// tournament, ranks from 1 to the number of confirmed registrations, unique over the listed and the unlisted ones, null
/// clears, unlisted keep theirs, and only changed ranks are returned.
/// </summary>
public class RegistrationSeedingTests
{
    private static readonly TournamentRegistrationId A = Id(1);
    private static readonly TournamentRegistrationId B = Id(2);
    private static readonly TournamentRegistrationId C = Id(3);
    private static readonly TournamentRegistrationId Pending = Id(4);

    private static readonly RegistrationSeedState[] Tournament =
    [
        new(A, RegistrationStatus.Confirmed, 1),
        new(B, RegistrationStatus.Confirmed, null),
        new(C, RegistrationStatus.Confirmed, 3),
        new(Pending, RegistrationStatus.Pending, null),
        new(Id(5), RegistrationStatus.Cancelled, null),
    ];

    [Fact]
    public void Apply_ReturnsOnlyTheRanksThatChange()
    {
        var changes = RegistrationSeeding.Apply(Tournament, [new(A, 1), new(B, 2), new(C, null)]);

        Assert.True(changes.IsSuccess);
        Assert.Equal(new Dictionary<TournamentRegistrationId, int?> { [B] = 2, [C] = null }, changes.Value);
    }

    [Fact]
    public void Apply_SwapInOneRequest_IsUniqueOverTheResult()
    {
        var changes = RegistrationSeeding.Apply(Tournament, [new(A, 3), new(C, 1)]);

        Assert.Equal(new Dictionary<TournamentRegistrationId, int?> { [A] = 3, [C] = 1 }, changes.Value);
    }

    [Fact]
    public void Apply_NothingRequested_ChangesNothing()
    {
        Assert.Empty(RegistrationSeeding.Apply(Tournament, []).Value);
    }

    [Theory]
    [InlineData(0, "registrations.seed_out_of_range")]
    [InlineData(-3, "registrations.seed_out_of_range")]
    [InlineData(4, "registrations.seed_out_of_range")]
    [InlineData(2, null)]
    [InlineData(1, "registrations.seed_duplicate")]
    [InlineData(3, "registrations.seed_duplicate")]
    public void Apply_RankBounds_AreOneToTheConfirmedCount_AndTakenRanksOfUnlistedRegistrationsCount(int rank, string? code)
    {
        var changes = RegistrationSeeding.Apply(Tournament, [new(B, rank)]);

        Assert.Equal(code, changes.IsFailure ? changes.Error.Code : null);
    }

    [Fact]
    public void Apply_RefusalsFollowTheEntryOrder_AndEveryCodeIsStable()
    {
        Assert.Equal("registrations.not_found_in_tournament", RegistrationSeeding.Apply(Tournament, [new(Id(9), 2)]).Error.Code);
        Assert.Equal("registrations.seed_not_confirmed", RegistrationSeeding.Apply(Tournament, [new(Pending, 2)]).Error.Code);
        Assert.Equal("registrations.seed_not_confirmed", RegistrationSeeding.Apply(Tournament, [new(Pending, null)]).Error.Code);
        Assert.Equal("registrations.seed_not_confirmed", RegistrationSeeding.Apply(Tournament, [new(Id(5), null)]).Error.Code);
        Assert.Equal("registrations.seed_duplicate", RegistrationSeeding.Apply(Tournament, [new(B, 2), new(B, 2)]).Error.Code);
        Assert.Equal("registrations.seed_duplicate", RegistrationSeeding.Apply(Tournament, [new(A, 2), new(B, 2)]).Error.Code);
        Assert.Equal("registrations.seed_not_confirmed", RegistrationSeeding.Apply(Tournament, [new(Pending, 2), new(Id(9), 2)]).Error.Code);
        Assert.Equal(ZonarHub.Domain.Common.ErrorType.Validation, RegistrationSeeding.Apply(Tournament, [new(Id(9), 2)]).Error.Type);
    }

    [Fact]
    public void Apply_UnlistedRankAboveANowSmallerConfirmedCount_IsKept()
    {
        // A cancelled registration left the confirmed count at 2 while C keeps rank 3; listing other entries still works.
        RegistrationSeedState[] tournament = [new(A, RegistrationStatus.Confirmed, null), new(C, RegistrationStatus.Confirmed, 3)];

        Assert.Equal(new Dictionary<TournamentRegistrationId, int?> { [A] = 1 }, RegistrationSeeding.Apply(tournament, [new(A, 1)]).Value);
    }

    private static TournamentRegistrationId Id(int n) => new(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"));
}
