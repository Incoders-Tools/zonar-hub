using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Common;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Registrations;
using ZonarHub.Domain.Tournaments;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using ZonarHub.Tests.Common;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations.RegistrationTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// EF Core tournament registrations (S4, D1, D2): every case of the former SQL test <c>tournament_registrations.sql</c>
/// against the C# create, transition and payment writes, the reads the repository port offers, and the capacity race
/// between concurrent writers of one tournament.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentRegistrationRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime Now = new(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Create_IsPendingAtRevisionZero_WithTheTournamentsOrganization_AndParticipantsBySlot()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);

        var created = await Repository(context).CreateAsync(Request(s.Limited, RegistrationSource.Public, RegistrationStatus.Pending,
            RegistrationPaymentStatus.Pending, "pair@example.test", "notes", true, (2, s.Players[2]), (1, s.Players[1])));

        var registration = created.Registration;
        Assert.Equal((new TournamentId(s.Limited), s.Organization), (registration.TournamentId, registration.OrganizationId.Value));
        Assert.Equal((RegistrationStatus.Pending, RegistrationSource.Public, RegistrationPaymentStatus.Pending),
            (registration.Status, registration.Source, registration.PaymentStatus));
        Assert.Equal(("pair@example.test", "notes", true, 0), (registration.ContactEmail, registration.Notes, registration.PublicNameConsent, registration.Revision));
        Assert.Equal((Now, Now), (registration.CreatedAtUtc, registration.UpdatedAtUtc));
        Assert.Equal(DateTimeKind.Utc, registration.CreatedAtUtc.Kind);
        Assert.Equal([new RegistrationParticipant(1, new PlayerId(s.Players[1])), new RegistrationParticipant(2, new PlayerId(s.Players[2]))],
            registration.Participants);
        Assert.Equal(
            [new RegisteredParticipant(1, new PlayerId(s.Players[1]), "First1", "Last1", "Club 1", Female, Fourth, new DateOnly(1990, 5, 1)),
                new RegisteredParticipant(2, new PlayerId(s.Players[2]), "First2", "Last2", null, null, null, null)],
            created.Participants);
        Assert.Equal(new TournamentRegistrationVersion(registration.Id, 0), created.Version);
        Assert.Empty(context.ChangeTracker.Entries());
        await AssertStoredAsync(s.Db, registration.Id.Value, "pending", 0, active: true, s.Limited);
    }

    [Fact]
    public async Task Create_StoresTheGenderReviewFlag_AndConfirmingClearsIt_WhileOtherMovesKeepIt()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);

        var flagged = await repository.CreateAsync(s.Pair(s.Unlimited, 1, 2).ForGenderReview());
        var plain = await repository.CreateAsync(s.Pair(s.Unlimited, 3, 4));
        var waitlisted = await repository.TransitionAsync(flagged.Version, RegistrationStatus.Waitlisted);
        var confirmed = await repository.TransitionAsync(waitlisted.Version, RegistrationStatus.Confirmed);

        Assert.Equal((true, false), (flagged.Registration.RequiresGenderReview, plain.Registration.RequiresGenderReview));
        Assert.Equal(RegistrationStatus.Pending, flagged.Registration.Status);
        Assert.True(waitlisted.Registration.RequiresGenderReview);
        Assert.False(confirmed.Registration.RequiresGenderReview);
        await using var read = Context(s.Db);
        Assert.False(await read.TournamentRegistrations.Where(r => r.Id == flagged.Registration.Id.Value).Select(r => r.RequiresGenderReview).SingleAsync());
        Assert.False((await repository.GetAsync(s.Unlimited, plain.Registration.Id))!.Registration.RequiresGenderReview);
    }

    [Fact]
    public async Task Create_PlayerWithAnActiveRegistration_IsRefused_ButMayRegisterInAnotherTournament()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        await repository.CreateAsync(s.Pair(s.Limited, 1, 2));

        var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(s.Pair(s.Limited, 3, 2)));
        var other = await repository.CreateAsync(Request(s.Unlimited, RegistrationSource.Admin, RegistrationStatus.Confirmed,
            RegistrationPaymentStatus.NotRequired, null, null, false, (1, s.Players[1]), (2, s.Players[2])));

        Assert.Same(RegistrationErrors.PlayerAlreadyRegistered, refused.Error);
        Assert.Equal(1, await repository.CountAsync(s.Limited, []));
        Assert.Equal(RegistrationStatus.Confirmed, other.Registration.Status);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Create_PlayerOfAnotherOrganizationOrUnknownPlayerOrTournament_IsRefused()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);

        var foreign = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(s.Pair(s.Limited, 9, 3)));
        var unknown = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(
            Request(s.Limited, RegistrationSource.Admin, RegistrationStatus.Pending, RegistrationPaymentStatus.NotRequired, null, null, false,
                (1, s.Players[3]), (2, Guid.NewGuid()))));
        var tournament = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(s.Pair(Guid.NewGuid(), 4, 3)));

        Assert.Same(RegistrationErrors.PlayerNotFound, foreign.Error);
        Assert.Same(RegistrationErrors.PlayerNotFound, unknown.Error);
        Assert.Same(RegistrationErrors.TournamentNotFound, tournament.Error);
        Assert.Equal(0, await repository.CountAsync(s.Limited, []));
    }

    [Fact]
    public async Task Create_Pending_IsWaitlisted_OnceConfirmedPlusPendingReachMaxPairs()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);

        var first = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        var second = await repository.CreateAsync(s.Pair(s.Limited, 3, 4));
        var third = await repository.CreateAsync(s.Pair(s.Limited, 5, 6));

        Assert.Equal(
            [RegistrationStatus.Pending, RegistrationStatus.Pending, RegistrationStatus.Waitlisted],
            new[] { first, second, third }.Select(d => d.Registration.Status));
        await AssertStoredAsync(s.Db, third.Registration.Id.Value, "waitlisted", 0, active: true, s.Limited);
    }

    [Fact]
    public async Task Create_WithoutALimit_NeverWaitlists()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        await s.SeedAsync(s.Row(s.ZeroLimit, "confirmed", 1), s.Row(s.ZeroLimit, "confirmed", 2));

        var created = await repository.CreateAsync(s.Pair(s.ZeroLimit, 3, 4));
        var confirmed = await repository.CreateAsync(Request(s.ZeroLimit, RegistrationSource.Admin, RegistrationStatus.Confirmed,
            RegistrationPaymentStatus.NotRequired, null, null, false, (1, s.Players[5])));

        Assert.Equal((RegistrationStatus.Pending, RegistrationStatus.Confirmed), (created.Registration.Status, confirmed.Registration.Status));
    }

    [Fact]
    public async Task Transition_StaleRevision_IsRefusedWithoutWriting_AndTheCurrentOneMovesToTheNextRevision()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var clock = new TestClock(Now);
        var repository = Repository(context, clock);
        var created = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        var id = created.Registration.Id;

        var stale = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.TransitionAsync(new TournamentRegistrationVersion(id, 5), RegistrationStatus.Confirmed));
        await AssertStoredAsync(s.Db, id.Value, "pending", 0, active: true, s.Limited);
        clock.UtcNow = Now.AddMinutes(1);
        var confirmed = await repository.TransitionAsync(created.Version, RegistrationStatus.Confirmed);

        Assert.Same(RegistrationErrors.ConcurrentModification, stale.Error);
        Assert.Equal((RegistrationStatus.Confirmed, 1), (confirmed.Registration.Status, confirmed.Registration.Revision));
        Assert.Equal((Now, Now.AddMinutes(1)), (confirmed.Registration.CreatedAtUtc, confirmed.Registration.UpdatedAtUtc));
        Assert.Equal(2, confirmed.Participants.Count);
        Assert.Empty(context.ChangeTracker.Entries());
        await AssertStoredAsync(s.Db, id.Value, "confirmed", 1, active: true, s.Limited);
    }

    [Fact]
    public async Task Confirming_BeyondMaxPairs_IsCapacityReached_FromTheWaitlistAndOnCreate()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var first = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        var second = await repository.CreateAsync(s.Pair(s.Limited, 3, 4));
        var waitlisted = await repository.CreateAsync(s.Pair(s.Limited, 5, 6));
        await repository.TransitionAsync(first.Version, RegistrationStatus.Confirmed);
        await repository.TransitionAsync(second.Version, RegistrationStatus.Confirmed);

        var fromWaitlist = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.TransitionAsync(waitlisted.Version, RegistrationStatus.Confirmed));
        var onCreate = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(
            Request(s.Limited, RegistrationSource.Admin, RegistrationStatus.Confirmed, RegistrationPaymentStatus.NotRequired, null, null, false,
                (1, s.Players[8]), (2, s.Players[7]))));

        Assert.Same(RegistrationErrors.CapacityReached, fromWaitlist.Error);
        Assert.Same(RegistrationErrors.CapacityReached, onCreate.Error);
        await AssertStoredAsync(s.Db, waitlisted.Registration.Id.Value, "waitlisted", 0, active: true, s.Limited);
        Assert.Equal(3, await repository.CountAsync(s.Limited, []));
    }

    [Theory]
    [InlineData("pending", RegistrationStatus.Pending, false)]
    [InlineData("pending", RegistrationStatus.Confirmed, true)]
    [InlineData("pending", RegistrationStatus.Rejected, true)]
    [InlineData("pending", RegistrationStatus.Waitlisted, true)]
    [InlineData("pending", RegistrationStatus.Cancelled, true)]
    [InlineData("waitlisted", RegistrationStatus.Pending, false)]
    [InlineData("waitlisted", RegistrationStatus.Confirmed, true)]
    [InlineData("waitlisted", RegistrationStatus.Rejected, false)]
    [InlineData("waitlisted", RegistrationStatus.Waitlisted, false)]
    [InlineData("waitlisted", RegistrationStatus.Cancelled, true)]
    [InlineData("confirmed", RegistrationStatus.Pending, false)]
    [InlineData("confirmed", RegistrationStatus.Confirmed, false)]
    [InlineData("confirmed", RegistrationStatus.Rejected, false)]
    [InlineData("confirmed", RegistrationStatus.Waitlisted, false)]
    [InlineData("confirmed", RegistrationStatus.Cancelled, true)]
    [InlineData("rejected", RegistrationStatus.Pending, false)]
    [InlineData("rejected", RegistrationStatus.Confirmed, false)]
    [InlineData("rejected", RegistrationStatus.Cancelled, false)]
    [InlineData("cancelled", RegistrationStatus.Pending, false)]
    [InlineData("cancelled", RegistrationStatus.Confirmed, false)]
    [InlineData("cancelled", RegistrationStatus.Rejected, false)]
    public async Task Transition_FollowsTheD2Table_AndKeepsTheActiveFlagsInStep(string from, RegistrationStatus to, bool allowed)
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, from, 1, 2);
        await s.SeedAsync(row);
        await using var context = Context(s.Db);
        var version = new TournamentRegistrationVersion(new TournamentRegistrationId(row.Id), 0);

        if (!allowed)
        {
            var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).TransitionAsync(version, to));
            Assert.Same(RegistrationErrors.InvalidTransition, refused.Error);
            await AssertStoredAsync(s.Db, row.Id, from, 0, row.IsActive, s.Unlimited);
            return;
        }

        var moved = await Repository(context).TransitionAsync(version, to);

        var active = to is not (RegistrationStatus.Rejected or RegistrationStatus.Cancelled);
        Assert.Equal((to, 1), (moved.Registration.Status, moved.Registration.Revision));
        await AssertStoredAsync(s.Db, row.Id, moved.Registration.Status.ToString().ToLowerInvariant(), 1, active, s.Unlimited);
    }

    [Fact]
    public async Task Cancelling_FreesThePlaceAndThePlayers()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var r1 = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        var r2 = await repository.CreateAsync(s.Pair(s.Limited, 3, 4));
        var r3 = await repository.CreateAsync(s.Pair(s.Limited, 5, 6));
        r1 = await repository.TransitionAsync(r1.Version, RegistrationStatus.Confirmed);
        await repository.TransitionAsync(r2.Version, RegistrationStatus.Confirmed);

        var cancelled = await repository.TransitionAsync(r1.Version, RegistrationStatus.Cancelled);
        var final = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.TransitionAsync(cancelled.Version, RegistrationStatus.Confirmed));
        var fromWaitlist = await repository.TransitionAsync(r3.Version, RegistrationStatus.Confirmed);
        var freedPlayer = await repository.CreateAsync(s.Pair(s.Limited, 7, 1));

        Assert.Equal((RegistrationStatus.Cancelled, 2), (cancelled.Registration.Status, cancelled.Registration.Revision));
        await AssertStoredAsync(s.Db, r1.Registration.Id.Value, "cancelled", 2, active: false, s.Limited);
        Assert.Same(RegistrationErrors.InvalidTransition, final.Error);
        Assert.Equal(RegistrationStatus.Confirmed, fromWaitlist.Registration.Status);
        Assert.Equal(RegistrationStatus.Waitlisted, freedPlayer.Registration.Status);
        Assert.Equal(2, await repository.CountAsync(s.Limited, [RegistrationStatus.Confirmed]));
    }

    [Fact]
    public async Task SetPaymentStatus_StaleIsRefused_AndTheCurrentOneBumpsTheRevisionInAnyStatus()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var clock = new TestClock(Now);
        var repository = Repository(context, clock);
        var created = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        var cancelled = await repository.TransitionAsync(created.Version, RegistrationStatus.Cancelled);

        var stale = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.SetPaymentStatusAsync(created.Version, RegistrationPaymentStatus.Paid));
        clock.UtcNow = Now.AddMinutes(6);
        var refunded = await repository.SetPaymentStatusAsync(cancelled.Version, RegistrationPaymentStatus.Refunded);

        Assert.Same(RegistrationErrors.ConcurrentModification, stale.Error);
        Assert.Equal((RegistrationPaymentStatus.Refunded, 2, RegistrationStatus.Cancelled),
            (refunded.Registration.PaymentStatus, refunded.Registration.Revision, refunded.Registration.Status));
        Assert.Equal(Now.AddMinutes(6), refunded.Registration.UpdatedAtUtc);
        Assert.Empty(context.ChangeTracker.Entries());
        await AssertStoredAsync(s.Db, created.Registration.Id.Value, "cancelled", 2, active: false, s.Limited);
    }

    [Fact]
    public async Task Availability_IsStoredOnCreate_ReplacedAndClearedAtTheNextRevision_AndStaleIsRefused()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var evenings = RegistrationAvailability.Reconstitute(
            AvailabilityKind.Available,
            [new AvailabilityWindow(new DateOnly(2026, 6, 2), new TimeOnly(18, 0), new TimeOnly(21, 0)),
                new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(19, 30), new TimeOnly(22, 0))]);
        var mornings = RegistrationAvailability.Reconstitute(
            AvailabilityKind.Unavailable, [new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(8, 0), new TimeOnly(12, 0))]);

        var created = await repository.CreateAsync(s.Pair(s.Unlimited, 1, 2).WithAvailability(evenings));
        var replaced = await repository.SetAvailabilityAsync(created.Version, mornings);
        var stale = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.SetAvailabilityAsync(created.Version, null));
        var read = await repository.GetAsync(s.Unlimited, created.Registration.Id);
        var cleared = await repository.SetAvailabilityAsync(replaced.Version, null);

        Assert.Equal(AvailabilityKind.Available, created.Registration.Availability!.Kind);
        Assert.Equal(
            [new AvailabilityWindow(new DateOnly(2026, 6, 1), new TimeOnly(19, 30), new TimeOnly(22, 0)),
                new AvailabilityWindow(new DateOnly(2026, 6, 2), new TimeOnly(18, 0), new TimeOnly(21, 0))],
            created.Registration.Availability.Windows);
        Assert.Equal((AvailabilityKind.Unavailable, 1), (replaced.Registration.Availability!.Kind, replaced.Registration.Revision));
        Assert.Equal(mornings.Windows, read!.Registration.Availability!.Windows);
        Assert.Same(RegistrationErrors.ConcurrentModification, stale.Error);
        Assert.Equal((null, 2), (cleared.Registration.Availability, cleared.Registration.Revision));
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null((await repository.CreateAsync(s.Pair(s.Unlimited, 3, 4))).Registration.Availability);
    }

    [Fact]
    public async Task Reads_StoredAvailabilityKindOutsideTheContract_IsRejected()
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, "pending");
        row.Availability = new RegistrationAvailabilityDocument { Kind = "maybe" };
        await s.SeedAsync(row);
        await using var context = Context(s.Db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository(context).ListByTournamentAsync(s.Unlimited));
    }

    [Fact]
    public async Task EveryPaymentStatus_AndSource_RoundTrip()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var created = await repository.CreateAsync(Request(s.Unlimited, RegistrationSource.Admin, RegistrationStatus.Pending,
            RegistrationPaymentStatus.NotRequired, null, null, false, (1, s.Players[1])));
        var version = created.Version;

        foreach (var payment in Enum.GetValues<RegistrationPaymentStatus>())
        {
            var written = await repository.SetPaymentStatusAsync(version, payment);
            Assert.Equal((payment, RegistrationSource.Admin), (written.Registration.PaymentStatus, written.Registration.Source));
            version = written.Version;
        }
    }

    [Fact]
    public async Task DeletedRegistration_IsAConcurrentChangeForEveryWrite_AndTakesItsParticipants()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var created = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));
        await ExecuteAsync(s.Db, "DELETE FROM tournament_registrations WHERE id = $1", created.Registration.Id.Value);

        var transition = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.TransitionAsync(created.Version, RegistrationStatus.Cancelled));
        var payment = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.SetPaymentStatusAsync(created.Version, RegistrationPaymentStatus.Paid));

        Assert.Same(RegistrationErrors.ConcurrentModification, transition.Error);
        Assert.Same(RegistrationErrors.ConcurrentModification, payment.Error);
        Assert.Null(await repository.GetAsync(s.Limited, created.Registration.Id));
        Assert.Equal(0, await context.TournamentRegistrationParticipants.CountAsync(p => p.RegistrationId == created.Registration.Id.Value));
    }

    [Fact]
    public async Task InvalidArguments_AreNotConflicts()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var created = await repository.CreateAsync(s.Pair(s.Unlimited, 1, 2));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.TransitionAsync(created.Version, (RegistrationStatus)99));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => repository.SetPaymentStatusAsync(created.Version, (RegistrationPaymentStatus)99));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.CreateAsync(
            Request(s.Unlimited, (RegistrationSource)99, RegistrationStatus.Pending, RegistrationPaymentStatus.Pending, "a@b.c", null, false, (1, s.Players[3]))));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.CreateAsync(
            Request(s.Unlimited, RegistrationSource.Admin, RegistrationStatus.Pending, (RegistrationPaymentStatus)99, null, null, false, (1, s.Players[3]))));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.CreateAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.TransitionAsync(null!, RegistrationStatus.Cancelled));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.SetPaymentStatusAsync(null!, RegistrationPaymentStatus.Paid));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.CountAsync(s.Unlimited, null!));
        Assert.Equal(1, await repository.CountAsync(s.Unlimited, []));
        await AssertStoredAsync(s.Db, created.Registration.Id.Value, "pending", 0, active: true, s.Unlimited);
    }

    [Fact]
    public async Task OneActiveRegistrationPerPlayer_HoldsForDirectWrites_AndARegisteredPlayerCannotBeDeleted()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        await Repository(context).CreateAsync(s.Pair(s.Unlimited, 1, 2));
        var other = s.Row(s.Unlimited, "pending");
        await s.SeedAsync(other);
        var classifier = new NpgsqlDatabaseErrorClassifier();

        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync(s.Db, Participant(other, 1, s.Players[1], active: true)));
        await SeedAsync(s.Db, Participant(other, 1, s.Players[1], active: false));
        var delete = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(s.Db, "DELETE FROM players WHERE id = $1", s.Players[1]));

        Assert.Equal(new DatabaseError(DatabaseErrorKind.UniqueViolation, "ux_tournament_registration_participants_active_player"),
            classifier.Classify(duplicate));
        Assert.Equal(new DatabaseError(DatabaseErrorKind.ForeignKeyViolation, "fk_tournament_registration_participants_player"),
            classifier.Classify(delete));
    }

    [Fact]
    public async Task List_IsByCreationThenId_WithParticipantsBySlot_AndAStatusFilter()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var clock = new TestClock(Now);
        var repository = Repository(context, clock);
        var later = await repository.CreateAsync(s.Pair(s.Unlimited, 1, 2));
        clock.UtcNow = Now.AddMinutes(-5);
        var earlier = await repository.CreateAsync(s.Pair(s.Unlimited, 3, 4));
        var empty = s.Row(s.Unlimited, "rejected");
        empty.CreatedAtUtc = Now.AddMinutes(5);
        await s.SeedAsync(empty);
        await repository.CreateAsync(s.Pair(s.Limited, 5, 6));

        var all = await repository.ListByTournamentAsync(s.Unlimited);
        var rejected = await repository.ListByTournamentAsync(s.Unlimited, RegistrationStatus.Rejected);

        Assert.Equal([earlier.Registration.Id.Value, later.Registration.Id.Value, empty.Id], all.Select(d => d.Registration.Id.Value));
        Assert.Equal([1, 2], all[0].Participants.Select(p => p.SlotNumber));
        Assert.Equal("First3 Last3", all[0].Participants[0].DisplayName);
        var none = Assert.Single(rejected);
        Assert.Empty(none.Participants);
        Assert.Empty(none.Registration.Participants);
        Assert.Empty(await repository.ListByTournamentAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListByPlayer_ReturnsThePlayersRegistrationsInTheStatuses_AcrossTournamentsOfTheOrganization()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var clock = new TestClock(Now);
        var repository = Repository(context, clock);
        var first = await repository.CreateAsync(s.Pair(s.Unlimited, 1, 2));
        clock.UtcNow = Now.AddMinutes(1);
        await repository.CreateAsync(s.Pair(s.SinglePlace, 4, 5));
        clock.UtcNow = Now.AddMinutes(2);
        var second = await repository.CreateAsync(s.Pair(s.SinglePlace, 3, 1));
        var rejected = s.Row(s.Limited, "rejected", 1);
        await s.SeedAsync(rejected);
        var player = new PlayerId(s.Players[1]);

        var open = await repository.ListByPlayerAsync(s.Organization, player, [RegistrationStatus.Pending, RegistrationStatus.Waitlisted]);
        var closed = await repository.ListByPlayerAsync(s.Organization, player, [RegistrationStatus.Rejected]);
        var foreign = await repository.ListByPlayerAsync(Guid.NewGuid(), player, [RegistrationStatus.Pending, RegistrationStatus.Waitlisted]);

        Assert.Equal([first.Registration.Id, second.Registration.Id], open.Select(d => d.Registration.Id));
        Assert.Equal([RegistrationStatus.Pending, RegistrationStatus.Waitlisted], open.Select(d => d.Registration.Status));
        Assert.Equal([2, 2], open.Select(d => d.Participants.Count));
        Assert.Equal(rejected.Id, Assert.Single(closed).Registration.Id.Value);
        Assert.Empty(foreign);
        Assert.Empty(await repository.ListByPlayerAsync(s.Organization, player, []));
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, "pending")]
    [InlineData(RegistrationStatus.Confirmed, "confirmed")]
    [InlineData(RegistrationStatus.Rejected, "rejected")]
    [InlineData(RegistrationStatus.Waitlisted, "waitlisted")]
    [InlineData(RegistrationStatus.Cancelled, "cancelled")]
    public async Task List_StatusFilter_MatchesTheStoredName(RegistrationStatus status, string stored)
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, stored, 1);
        await s.SeedAsync(row, s.Row(s.Unlimited, stored == "pending" ? "confirmed" : "pending", 2));
        await using var context = Context(s.Db);

        var listed = await Repository(context).ListByTournamentAsync(s.Unlimited, status);

        Assert.Equal((row.Id, status), (Assert.Single(listed).Registration.Id.Value, listed[0].Registration.Status));
    }

    [Fact]
    public async Task Get_IsScopedToTheTournament()
    {
        var s = await ScenarioAsync();
        await using var context = Context(s.Db);
        var repository = Repository(context);
        var created = await repository.CreateAsync(s.Pair(s.Limited, 1, 2));

        var found = await repository.GetAsync(s.Limited, created.Registration.Id);

        Assert.Equal(created.Registration.Id, found!.Registration.Id);
        Assert.Equal(created.Participants, found.Participants);
        Assert.Null(await repository.GetAsync(s.Unlimited, created.Registration.Id));
        Assert.Null(await repository.GetAsync(s.Limited, new TournamentRegistrationId(Guid.NewGuid())));
    }

    [Fact]
    public async Task Count_FiltersByDistinctStatuses_AndEmptyCountsAll()
    {
        var s = await ScenarioAsync();
        await s.SeedAsync(
            s.Row(s.Unlimited, "confirmed"), s.Row(s.Unlimited, "confirmed"), s.Row(s.Unlimited, "pending"),
            s.Row(s.Unlimited, "cancelled"), s.Row(s.Limited, "confirmed"));
        await using var context = Context(s.Db);
        var repository = Repository(context);

        Assert.Equal(3, await repository.CountAsync(s.Unlimited, [RegistrationStatus.Confirmed, RegistrationStatus.Pending, RegistrationStatus.Confirmed]));
        Assert.Equal(4, await repository.CountAsync(s.Unlimited, []));
        Assert.Equal(0, await repository.CountAsync(s.Unlimited, [RegistrationStatus.Waitlisted]));
    }

    [Theory]
    [InlineData("archived", "public", "pending")]
    [InlineData("pending", "kiosk", "pending")]
    [InlineData("pending", "public", "free")]
    public async Task Reads_StoredValuesOutsideTheContract_AreRejected(string status, string source, string payment)
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, "pending");
        (row.Status, row.Source, row.PaymentStatus) = (status, source, payment);
        await s.SeedAsync(row);
        await using var context = Context(s.Db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository(context).ListByTournamentAsync(s.Unlimited));
    }

    [Fact]
    public async Task ConcurrentConfirmedCreates_ForTheLastPlace_ConfirmOneAndRefuseTheOther()
    {
        var s = await ScenarioAsync();
        var outcomes = await RaceAsync(s.Db, ["INSERT", "tournament_registrations"], repository => repository.CreateAsync(
            Request(s.SinglePlace, RegistrationSource.Admin, RegistrationStatus.Confirmed, RegistrationPaymentStatus.NotRequired, null, null, false,
                (1, s.Players[1]))), repository => repository.CreateAsync(
            Request(s.SinglePlace, RegistrationSource.Admin, RegistrationStatus.Confirmed, RegistrationPaymentStatus.NotRequired, null, null, false,
                (1, s.Players[2]))));

        Assert.Single(outcomes, o => o.Details?.Registration.Status == RegistrationStatus.Confirmed);
        Assert.Single(outcomes, o => o.Error == RegistrationErrors.CapacityReached);
        await using var reader = Context(s.Db);
        Assert.Equal(1, await reader.TournamentRegistrations.CountAsync(r => r.TournamentId == s.SinglePlace));
    }

    [Fact]
    public async Task ConcurrentPendingCreates_ForTheLastPlace_KeepOnePendingAndWaitlistTheOther()
    {
        var s = await ScenarioAsync();
        var outcomes = await RaceAsync(s.Db, ["INSERT", "tournament_registrations"],
            repository => repository.CreateAsync(s.Pair(s.SinglePlace, 1, 2)),
            repository => repository.CreateAsync(s.Pair(s.SinglePlace, 3, 4)));

        Assert.Equal(
            [RegistrationStatus.Pending, RegistrationStatus.Waitlisted],
            outcomes.Select(o => o.Details!.Registration.Status).Order());
    }

    [Fact]
    public async Task ConcurrentConfirmations_OfTheLastPlace_ConfirmOneAndRefuseTheOther()
    {
        var s = await ScenarioAsync();
        var (first, second) = (s.Row(s.SinglePlace, "waitlisted", 1), s.Row(s.SinglePlace, "waitlisted", 2));
        await s.SeedAsync(first, second);

        var outcomes = await RaceAsync(s.Db, ["UPDATE", "tournament_registrations"],
            repository => repository.TransitionAsync(Version(first), RegistrationStatus.Confirmed),
            repository => repository.TransitionAsync(Version(second), RegistrationStatus.Confirmed));

        Assert.Single(outcomes, o => o.Details?.Registration.Status == RegistrationStatus.Confirmed);
        Assert.Single(outcomes, o => o.Error == RegistrationErrors.CapacityReached);
        await using var context = Context(s.Db);
        Assert.Equal(1, await Repository(context).CountAsync(s.SinglePlace, [RegistrationStatus.Confirmed]));
    }

    [Fact]
    public async Task ConcurrentCreates_WithTheSamePlayer_RegisterItOnce()
    {
        var s = await ScenarioAsync();
        var outcomes = await RaceAsync(s.Db, ["INSERT", "tournament_registrations"],
            repository => repository.CreateAsync(s.Pair(s.Unlimited, 1, 2)),
            repository => repository.CreateAsync(s.Pair(s.Unlimited, 3, 1)));

        Assert.Single(outcomes, o => o.Details is not null);
        Assert.Single(outcomes, o => o.Error == RegistrationErrors.PlayerAlreadyRegistered);
    }

    [Fact]
    public async Task RepeatedSerializationFailures_AreAConcurrentModification_AfterEveryAttempt()
    {
        var s = await ScenarioAsync();
        var waitlisted = s.Row(s.Unlimited, "waitlisted", 3);
        await s.SeedAsync(waitlisted);
        var attempts = 0;
        var failing = new BeforeCommandInterceptor(
            () =>
            {
                attempts++;
                throw new PostgresException("could not serialize access", "ERROR", "ERROR", PostgresErrorCodes.SerializationFailure);
            },
            "tournament_registrations",
            "WHERE");
        await using var context = Context(s.Db, failing);
        var repository = Repository(context);

        var create = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.CreateAsync(s.Pair(s.Unlimited, 1, 2)));
        var createAttempts = attempts;
        var transition = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => repository.TransitionAsync(Version(waitlisted), RegistrationStatus.Confirmed));

        Assert.Same(RegistrationErrors.ConcurrentModification, create.Error);
        Assert.Same(RegistrationErrors.ConcurrentModification, transition.Error);
        Assert.Equal((TournamentRegistrationRepository.MaxAttempts, 2 * TournamentRegistrationRepository.MaxAttempts), (createAttempts, attempts));
        Assert.Empty(context.ChangeTracker.Entries());
        await AssertStoredAsync(s.Db, waitlisted.Id, "waitlisted", 0, active: true, s.Unlimited);
    }

    [Fact]
    public async Task Transition_RevisionChangedByAnotherWriter_IsAConcurrentModification()
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, "pending", 1);
        await s.SeedAsync(row);
        var bumped = false;
        var otherWriter = new BeforeCommandInterceptor(async () =>
        {
            if (bumped)
                return;
            bumped = true;
            await ExecuteAsync(s.Db, "UPDATE tournament_registrations SET revision = revision + 1 WHERE id = $1", row.Id);
        }, "UPDATE", "tournament_registrations");
        await using var context = Context(s.Db, otherWriter);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => Repository(context).TransitionAsync(Version(row), RegistrationStatus.Cancelled));

        Assert.Same(RegistrationErrors.ConcurrentModification, error.Error);
        await AssertStoredAsync(s.Db, row.Id, "pending", 1, active: true, s.Unlimited);
    }

    [Fact]
    public async Task SetPaymentStatus_RevisionChangedByAnotherWriter_IsAConcurrentModification()
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, "confirmed", 1);
        await s.SeedAsync(row);
        var otherWriter = new BeforeCommandInterceptor(
            () => ExecuteAsync(s.Db, "UPDATE tournament_registrations SET revision = 7 WHERE id = $1", row.Id),
            "UPDATE", "tournament_registrations");
        await using var context = Context(s.Db, otherWriter);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(
            () => Repository(context).SetPaymentStatusAsync(Version(row), RegistrationPaymentStatus.Paid));

        Assert.Same(RegistrationErrors.ConcurrentModification, error.Error);
        Assert.Empty(context.ChangeTracker.Entries());
        await using var reader = Context(s.Db);
        var stored = await reader.TournamentRegistrations.SingleAsync(r => r.Id == row.Id);
        Assert.Equal(("pending", 7), (stored.PaymentStatus, stored.Revision));
    }

    [Fact]
    public async Task Create_ActivePlayerIndexViolation_IsPlayerAlreadyRegistered()
    {
        // PostgreSQL reports this race as a serialization failure (see ConcurrentCreates_WithTheSamePlayer_RegisterItOnce);
        // an engine that reports the unique index instead must give the same answer.
        var s = await ScenarioAsync();
        var duplicate = new BeforeCommandInterceptor(
            () => throw new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation,
                constraintName: "ux_tournament_registration_participants_active_player"),
            "INSERT", "tournament_registrations");
        await using var context = Context(s.Db, duplicate);

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).CreateAsync(s.Pair(s.Unlimited, 1, 2)));

        Assert.Same(RegistrationErrors.PlayerAlreadyRegistered, error.Error);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, await Repository(context).CountAsync(s.Unlimited, []));
    }

    [Fact]
    public async Task Writes_OtherStoreFailures_KeepTheProviderException()
    {
        var s = await ScenarioAsync();
        var row = s.Row(s.Unlimited, "pending", 1);
        await s.SeedAsync(row);
        var failing = new BeforeCommandInterceptor(
            () => throw new PostgresException("check failed", "ERROR", "ERROR", PostgresErrorCodes.CheckViolation),
            "UPDATE", "tournament_registrations");
        await using var context = Context(s.Db, failing);

        await Assert.ThrowsAsync<DbUpdateException>(() => Repository(context).SetPaymentStatusAsync(Version(row), RegistrationPaymentStatus.Paid));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SetSeedRanks_WritesTheChangedRanks_AndOnlyThoseMoveToTheNextRevision()
    {
        var s = await ScenarioAsync();
        var (a, b, c) = (s.Row(s.Unlimited, "confirmed", 1), s.Row(s.Unlimited, "confirmed", 2), s.Row(s.Unlimited, "confirmed", 3));
        c.SeedRank = 3;
        await s.SeedAsync(a, b, c);
        await using var context = Context(s.Db);
        var clock = new TestClock(Now.AddMinutes(5));
        var repository = Repository(context, clock);

        await repository.SetSeedRanksAsync(s.Unlimited, [Seed(a, 2), Seed(b, 1), Seed(c, 3)]);
        await repository.SetSeedRanksAsync(s.Unlimited, [Seed(c, null)]);

        var listed = await repository.ListByTournamentAsync(s.Unlimited);
        Assert.Equal(
            new[] { (a.Id, (int?)2, 1), (b.Id, 1, 1), (c.Id, null, 1) }.OrderBy(x => x.Item1),
            listed.Select(d => (d.Registration.Id.Value, d.Registration.SeedRank, d.Registration.Revision)).OrderBy(x => x.Item1));
        Assert.Equal(Now.AddMinutes(5), (await repository.GetAsync(s.Unlimited, new TournamentRegistrationId(a.Id)))!.Registration.UpdatedAtUtc);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("pending", "registrations.seed_not_confirmed")]
    [InlineData("otherTournament", "registrations.not_found_in_tournament")]
    [InlineData("outOfRange", "registrations.seed_out_of_range")]
    [InlineData("duplicate", "registrations.seed_duplicate")]
    public async Task SetSeedRanks_RefusedByTheRules_ThrowsTheRuleError_AndWritesNothing(string scenario, string code)
    {
        var s = await ScenarioAsync();
        var (a, b) = (s.Row(s.Unlimited, "confirmed", 1), s.Row(s.Unlimited, "confirmed", 2));
        a.SeedRank = 1;
        var pending = s.Row(s.Unlimited, "pending", 3);
        var elsewhere = s.Row(s.Limited, "confirmed", 4);
        await s.SeedAsync(a, b, pending, elsewhere);
        await using var context = Context(s.Db);
        var repository = Repository(context);
        RegistrationSeed[] seeds = scenario switch
        {
            "pending" => [Seed(b, 2), Seed(pending, 1)],
            "otherTournament" => [Seed(elsewhere, 2)],
            "outOfRange" => [Seed(b, 3)],
            _ => [Seed(b, 1)],
        };

        var refused = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.SetSeedRanksAsync(s.Unlimited, seeds));

        Assert.Equal(code, refused.Error.Code);
        var stored = await repository.ListByTournamentAsync(s.Unlimited);
        Assert.All(stored, d => Assert.Equal(0, d.Registration.Revision));
        Assert.Equal(
            new[] { (a.Id, (int?)1), (b.Id, null), (pending.Id, null) }.OrderBy(x => x.Item1),
            stored.Select(d => (d.Registration.Id.Value, d.Registration.SeedRank)).OrderBy(x => x.Item1));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Transition_LeavingConfirmed_ClearsTheSeedRank()
    {
        var s = await ScenarioAsync();
        var seeded = s.Row(s.Unlimited, "confirmed", 1, 2);
        seeded.SeedRank = 1;
        await s.SeedAsync(seeded);
        await using var context = Context(s.Db);

        var cancelled = await Repository(context).TransitionAsync(Version(seeded), RegistrationStatus.Cancelled);

        Assert.Equal((RegistrationStatus.Cancelled, (int?)null), (cancelled.Registration.Status, cancelled.Registration.SeedRank));
        await using var reader = Context(s.Db);
        Assert.Null((await reader.TournamentRegistrations.SingleAsync(r => r.Id == seeded.Id)).SeedRank);
    }

    private static RegistrationSeed Seed(TournamentRegistrationRow row, int? rank) => new(new TournamentRegistrationId(row.Id), rank);

    private static TournamentRegistrationRepository Repository(ZonarHubDbContext context, TestClock? clock = null) =>
        new(context, new NpgsqlDatabaseErrorClassifier(), clock ?? new TestClock(Now));

    /// <summary>
    /// Runs two writes on separate contexts and holds each one before its first command matching
    /// <paramref name="fragments"/> until both got there, so both read the same counts before either writes.
    /// </summary>
    private static async Task<List<Outcome>> RaceAsync(
        string db,
        string[] fragments,
        params Func<TournamentRegistrationRepository, Task<TournamentRegistrationDetails>>[] writes)
    {
        var rendezvous = new Rendezvous(writes.Length);
        var contexts = writes.Select(_ => Context(db, new BeforeCommandInterceptor(rendezvous.OnceForEachParty(), fragments))).ToList();
        try
        {
            return (await Task.WhenAll(writes.Select((write, i) => Task.Run(async () =>
            {
                try
                {
                    return new Outcome(await write(Repository(contexts[i])), null);
                }
                catch (PersistenceConflictException refused)
                {
                    return new Outcome(null, refused.Error);
                }
            })))).ToList();
        }
        finally
        {
            foreach (var context in contexts)
                await context.DisposeAsync();
        }
    }

    private async Task<Scenario> ScenarioAsync()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var (limited, unlimited, single, zero) =
            (Tournament(organization.Id, 2), Tournament(organization.Id, null), Tournament(organization.Id, 1), Tournament(organization.Id, 0));
        var players = Enumerable.Range(1, 9).Select(n => NewPlayer(n == 9 ? other.Id : organization.Id, n, n == 1 ? "Club 1" : null)).ToList();
        (players[0].GenderId, players[0].CategoryId, players[0].BirthDate) = (Female, Fourth, new DateOnly(1990, 5, 1));
        await SeedAsync(db, [limited, unlimited, single, zero, .. players]);
        return new Scenario(db, organization.Id, limited.Id, unlimited.Id, single.Id, zero.Id,
            players.Select((p, i) => (Number: i + 1, p.Id)).ToDictionary(p => p.Number, p => p.Id));
    }

    private static RegistrationRequest Request(
        Guid tournament,
        RegistrationSource source,
        RegistrationStatus status,
        RegistrationPaymentStatus payment,
        string? email,
        string? notes,
        bool consent,
        params (int Slot, Guid Player)[] participants) =>
        RegistrationRequest.Create(new TournamentId(tournament), source, status, payment, email, notes, consent,
            participants.Select(p => new RegistrationParticipant(p.Slot, new PlayerId(p.Player))).ToList()).Value;

    private static TournamentRegistrationParticipantRow Participant(TournamentRegistrationRow row, int slot, Guid player, bool active) => new()
    {
        RegistrationId = row.Id, SlotNumber = slot, TournamentId = row.TournamentId, ActiveTournamentId = active ? row.TournamentId : null,
        PlayerId = player,
    };

    private static TournamentRegistrationVersion Version(TournamentRegistrationRow row) => new(new TournamentRegistrationId(row.Id), row.Revision);

    private static async Task AssertStoredAsync(string db, Guid id, string status, int revision, bool active, Guid tournament)
    {
        await using var reader = Context(db);
        var row = await reader.TournamentRegistrations.SingleAsync(r => r.Id == id);
        var participants = await reader.TournamentRegistrationParticipants.Where(p => p.RegistrationId == id).ToListAsync();
        Assert.Equal((status, revision, active), (row.Status, row.Revision, row.IsActive));
        Assert.All(participants, p => Assert.Equal(active ? tournament : null, p.ActiveTournamentId));
    }

    private sealed record Outcome(TournamentRegistrationDetails? Details, Error? Error);

    private sealed record Scenario(
        string Db,
        Guid Organization,
        Guid Limited,
        Guid Unlimited,
        Guid SinglePlace,
        Guid ZeroLimit,
        Dictionary<int, Guid> Players)
    {
        private readonly Dictionary<Guid, List<TournamentRegistrationParticipantRow>> _participants = [];

        /// <summary>A public pending request with <paramref name="first"/> in slot 1 and <paramref name="second"/> in slot 2.</summary>
        public RegistrationRequest Pair(Guid tournament, int first, int second) => Request(
            tournament, RegistrationSource.Public, RegistrationStatus.Pending, RegistrationPaymentStatus.Pending, "pair@example.test", null,
            false, (2, Players[second]), (1, Players[first]));

        /// <summary>An admin registration at revision 0 with the numbered players by slot; stored by <see cref="SeedAsync"/>.</summary>
        public TournamentRegistrationRow Row(Guid tournament, string status, params int[] players)
        {
            var active = status is not ("rejected" or "cancelled");
            var row = new TournamentRegistrationRow
            {
                Id = Guid.NewGuid(), TournamentId = tournament, OrganizationId = Organization, Status = status, Source = "admin",
                PaymentStatus = "pending", IsActive = active, Revision = 0, CreatedAtUtc = Created, UpdatedAtUtc = Created,
            };
            _participants[row.Id] = players.Select((number, i) => Participant(row, i + 1, Players[number], active)).ToList();
            return row;
        }

        public Task SeedAsync(params TournamentRegistrationRow[] rows) =>
            RegistrationTestData.SeedAsync(Db, [.. rows, .. rows.SelectMany(r => _participants[r.Id])]);
    }
}
