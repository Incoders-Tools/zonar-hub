using Microsoft.EntityFrameworkCore;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The admin tournament store against PostgreSQL: immediate writes that return the stored row, the public slug
/// conflict the slug generator retries on, and <see cref="PersistenceErrors.Conflict"/> for every other unique or
/// foreign key violation.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class TournamentAdminRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Add_StoresEveryColumnImmediately_AndReturnsTheStoredRow()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var complex = VenueData.Complex(organizationId);
        await VenueData.StoreAsync(connection, complex);
        var courts = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var dto = Dto(organizationId, isPublic: true, publicSlug: Slug()) with
        {
            Key = "open-cup",
            ComplexId = complex.Id,
            CategoryId = Guid.NewGuid(),
            GenderId = Guid.NewGuid(),
            ModalityId = Guid.NewGuid(),
            TournamentTypeId = Guid.NewGuid(),
            RuleSetId = Guid.NewGuid(),
            Status = "registration_open",
            RegistrationStartDate = new DateOnly(2026, 5, 1),
            RegistrationEndDate = new DateOnly(2026, 5, 20),
            MaxPairs = 32,
            Description = "Summer",
            Rules = "Best of three",
            ImageUrl = "image.png",
            CoverImageUrl = "cover.png",
            RegistrationFeePerPair = 1234.567m,
            PrizeMoney = 50000m,
            PointsToAward = 100,
            SumValue = 7.5m,
            Observations = "Bring balls",
            SelectedCourtIds = courts,
            CategoryTolerance = 2,
        };
        await using var context = VenueData.Context(connection);

        var saved = await Repository(context).AddAsync(dto);

        Assert.Equal(dto with { RegistrationFeePerPair = 1234.57m, SelectedCourtIds = saved.SelectedCourtIds }, saved);
        Assert.Equal(courts, saved.SelectedCourtIds);
        Assert.Empty(context.ChangeTracker.Entries());
        await using var verify = VenueData.Context(connection);
        var read = await Repository(verify).GetByIdAsync(dto.Id);
        Assert.Equal(saved with { SelectedCourtIds = read!.SelectedCourtIds }, read);
        Assert.Equal(courts, read.SelectedCourtIds);
    }

    [Fact]
    public async Task GetById_RowWithoutVisibilityOrCourts_MapsToNotPublic_AndUnknownIdReturnsNull()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var row = TestRows.Tournament(organizationId, []);
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);

        var read = await repository.GetByIdAsync(row.Id);

        Assert.NotNull(read);
        Assert.False(read.IsPublic);
        Assert.Null(read.PublicSlug);
        Assert.Empty(read.SelectedCourtIds);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListByOrganization_ReturnsOnlyThatOrganization_NewestStartFirst()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var (_, otherId) = await OrganizationAsync();
        await using (var context = VenueData.Context(connection))
        {
            var repository = Repository(context);
            await repository.AddAsync(Dto(organizationId) with { Name = "Early", StartDate = new DateOnly(2026, 1, 1) });
            await repository.AddAsync(Dto(organizationId) with { Name = "Late", StartDate = new DateOnly(2026, 9, 1) });
            await repository.AddAsync(Dto(otherId) with { Name = "Foreign" });
        }

        await using var verify = VenueData.Context(connection);
        var list = await Repository(verify).ListByOrganizationAsync(organizationId);

        Assert.Equal(["Late", "Early"], list.Select(t => t.Name));
    }

    [Fact]
    public async Task Add_PublicSlugTaken_ThrowsSlugConflict_StoresNothing_AndARetryWithAnotherSlugSucceeds()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var slug = Slug();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        await repository.AddAsync(Dto(organizationId, true, slug));
        var dto = Dto(organizationId, true, slug);

        var error = await Assert.ThrowsAsync<TournamentPublicSlugConflictException>(() => repository.AddAsync(dto));

        Assert.Equal(slug, error.PublicSlug);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null(await repository.GetByIdAsync(dto.Id));
        var retried = await repository.AddAsync(dto with { PublicSlug = Slug() });
        Assert.Equal(dto.Id, retried.Id);
    }

    [Theory]
    [InlineData("key")]
    [InlineData("organization")]
    public async Task Add_AnotherUniqueOrForeignKeyViolation_RaisesConflict(string violation)
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        await repository.AddAsync(Dto(organizationId) with { Key = "taken" });
        var dto = violation == "key"
            ? Dto(organizationId, true, Slug()) with { Key = "taken" }
            : Dto(Guid.NewGuid(), true, Slug());

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.AddAsync(dto));

        Assert.Equal(PersistenceErrors.Conflict, error.Error);
        Assert.NotNull(error.InnerException);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Add_AnotherStoreFailure_IsNotMapped()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => Repository(context).AddAsync(Dto(organizationId) with { Name = new string('n', 201) }));

        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Update_OverwritesEveryColumnImmediately_AndReturnsTheStoredRow()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var (_, movedTo) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var original = await repository.AddAsync(Dto(organizationId, true, Slug()) with { Description = "Old", MaxPairs = 8 });
        var later = original.UpdatedAtUtc.AddDays(1);
        var changed = original with
        {
            OrganizationId = movedTo,
            Name = "Renamed",
            Status = "finished",
            Description = null,
            MaxPairs = 16,
            PrizeMoney = 10.005m,
            IsActive = false,
            IsPublic = false,
            PublicSlug = null,
            SelectedCourtIds = [Guid.NewGuid()],
            UpdatedAtUtc = later,
            CategoryTolerance = 3,
        };

        var saved = await repository.UpdateAsync(changed);

        Assert.Equal(changed with { PrizeMoney = 10.01m, SelectedCourtIds = saved.SelectedCourtIds }, saved);
        Assert.Equal(changed.SelectedCourtIds, saved.SelectedCourtIds);
        await using var verify = VenueData.Context(connection);
        var read = await Repository(verify).GetByIdAsync(original.Id);
        Assert.Equal(("Renamed", movedTo, (string?)null, later, 3), (read!.Name, read.OrganizationId, read.PublicSlug, read.UpdatedAtUtc, read.CategoryTolerance));
    }

    [Fact]
    public async Task Update_UnknownTournament_WritesNothing_AndReturnsTheGivenValues()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var dto = Dto(organizationId, true, Slug());

        var saved = await repository.UpdateAsync(dto);

        Assert.Equal(dto with { SelectedCourtIds = saved.SelectedCourtIds }, saved);
        Assert.Null(await repository.GetByIdAsync(dto.Id));
    }

    [Fact]
    public async Task Update_PublicSlugTaken_ThrowsSlugConflict_AndKeepsTheRow()
    {
        var (connection, organizationId) = await OrganizationAsync();
        var taken = Slug();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        await repository.AddAsync(Dto(organizationId, true, taken));
        var mine = await repository.AddAsync(Dto(organizationId, true, Slug()));

        var error = await Assert.ThrowsAsync<TournamentPublicSlugConflictException>(
            () => repository.UpdateAsync(mine with { PublicSlug = taken, Name = "Renamed" }));

        Assert.Equal(taken, error.PublicSlug);
        var read = await repository.GetByIdAsync(mine.Id);
        Assert.Equal((mine.Name, mine.PublicSlug), (read!.Name, read.PublicSlug));
    }

    [Fact]
    public async Task Update_AnotherUniqueViolation_RaisesConflict()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        await repository.AddAsync(Dto(organizationId) with { Key = "taken" });
        var mine = await repository.AddAsync(Dto(organizationId) with { Key = "mine" });

        var error = await Assert.ThrowsAsync<PersistenceConflictException>(() => repository.UpdateAsync(mine with { Key = "taken" }));

        Assert.Equal(PersistenceErrors.Conflict, error.Error);
        Assert.NotNull(error.InnerException);
        Assert.Equal("mine", (await repository.GetByIdAsync(mine.Id))!.Key);
    }

    [Fact]
    public async Task Update_AnotherStoreFailure_IsNotMapped()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var mine = await repository.AddAsync(Dto(organizationId));

        var error = await Assert.ThrowsAnyAsync<Exception>(
            () => repository.UpdateAsync(mine with { Name = new string('n', 201) }));

        Assert.IsNotType<PersistenceConflictException>(error);
        Assert.IsNotType<TournamentPublicSlugConflictException>(error);
    }

    [Fact]
    public async Task Delete_RemovesTheTournamentImmediately_AndAnUnknownIdIsNoError()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var saved = await repository.AddAsync(Dto(organizationId));

        await repository.DeleteAsync(saved.Id);
        await repository.DeleteAsync(Guid.NewGuid());

        await using var verify = VenueData.Context(connection);
        Assert.Null(await Repository(verify).GetByIdAsync(saved.Id));
    }

    [Fact]
    public async Task SetRegistrationsClosed_ClosesAtTheTime_ARepeatKeepsTheFirstTime_AndReopenClears()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var stored = await repository.AddAsync(Dto(organizationId));
        var closedAt = VenueData.Now.AddHours(1);

        await repository.SetRegistrationsClosedAsync(stored.Id, true, closedAt);
        await repository.SetRegistrationsClosedAsync(stored.Id, true, closedAt.AddHours(1));
        var closed = await repository.GetByIdAsync(stored.Id);
        await repository.SetRegistrationsClosedAsync(stored.Id, false, closedAt.AddHours(2));
        await repository.SetRegistrationsClosedAsync(stored.Id, false, closedAt.AddHours(3));
        var reopened = await repository.GetByIdAsync(stored.Id);

        Assert.Equal((false, (DateTime?)null), (stored.RegistrationsClosed, stored.RegistrationsClosedAtUtc));
        Assert.Equal(stored with { RegistrationsClosed = true, RegistrationsClosedAtUtc = closedAt, UpdatedAtUtc = closedAt, SelectedCourtIds = closed!.SelectedCourtIds }, closed);
        Assert.Equal(DateTimeKind.Utc, closed.RegistrationsClosedAtUtc!.Value.Kind);
        Assert.Equal((false, (DateTime?)null, closedAt.AddHours(2)), (reopened!.RegistrationsClosed, reopened.RegistrationsClosedAtUtc, reopened.UpdatedAtUtc));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SetRegistrationsClosed_UnknownTournament_WritesNothing()
    {
        var (connection, _) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var id = Guid.NewGuid();

        await Repository(context).SetRegistrationsClosedAsync(id, true, VenueData.Now);

        Assert.Null(await Repository(context).GetByIdAsync(id));
    }

    [Fact]
    public async Task Update_KeepsTheStoredRegistrationClosing_WhateverTheGivenValues()
    {
        var (connection, organizationId) = await OrganizationAsync();
        await using var context = VenueData.Context(connection);
        var repository = Repository(context);
        var stored = await repository.AddAsync(Dto(organizationId));
        await repository.SetRegistrationsClosedAsync(stored.Id, true, VenueData.Now);

        // A tournament edit read before the close must not reopen it.
        var saved = await repository.UpdateAsync(stored with { Name = "Renamed", RegistrationsClosed = false, RegistrationsClosedAtUtc = null });

        Assert.Equal(("Renamed", true, (DateTime?)VenueData.Now), (saved.Name, saved.RegistrationsClosed, saved.RegistrationsClosedAtUtc));
    }

    private static TournamentAdminRepository Repository(ZonarHubDbContext context) => new(context, VenueData.Classifier);

    private async Task<(string Connection, Guid OrganizationId)> OrganizationAsync()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        return (connection, (await VenueData.OrganizationAsync(connection)).Id);
    }

    private static string Slug() => "open-cup-" + Guid.NewGuid().ToString("N")[..12];

    private static TournamentAdminDto Dto(Guid organizationId, bool isPublic = false, string? publicSlug = null) => new(
        Guid.NewGuid(), organizationId, "Open Cup", null, null, VenueData.PadelSportId, null, null, null, null, null, null,
        new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), null, null, null, null, null, null, null,
        null, null, null, null, null, true, [], VenueData.Earlier, VenueData.Now, isPublic, publicSlug);
}
