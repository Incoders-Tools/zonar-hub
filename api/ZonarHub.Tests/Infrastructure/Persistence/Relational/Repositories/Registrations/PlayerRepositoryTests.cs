using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Players;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;
using static ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations.RegistrationTestData;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>EF Core players (S3, D1): organization-scoped reads, lowercase email, unique-index conflicts by name.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class PlayerRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly DateTime Updated = new(2026, 11, 2, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetById_MapsEveryColumn_AndIsScopedToTheOrganization()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var user = User();
        await SeedAsync(db, user);
        var player = Sample(new OrganizationId(organization.Id), new UserId(user.Id));
        await using var context = Context(db);
        await Repository(context).AddAsync(player);

        var stored = await Repository(context).GetByIdAsync(new OrganizationId(organization.Id), player.Id);

        Assert.NotNull(stored);
        Assert.Equal((player.Id, player.OrganizationId, player.UserId), (stored.Id, stored.OrganizationId, stored.UserId));
        Assert.Equal(("Ana", "Pérez", "ana@example.com"), (stored.FirstName, stored.LastName, stored.Email));
        Assert.Equal(("+54 11", "30111222", "Club Norte"), (stored.Phone, stored.DocumentId, stored.Club));
        Assert.Equal(new DateOnly(1990, 5, 1), stored.BirthDate);
        Assert.Equal((Female, Fourth), (stored.GenderId!.Value, stored.CategoryId!.Value));
        Assert.False(stored.IsActive);
        Assert.Equal((Created, Updated), (stored.CreatedAtUtc, stored.UpdatedAtUtc));
        Assert.Equal(DateTimeKind.Utc, stored.UpdatedAtUtc.Kind);
        Assert.Null(await Repository(context).GetByIdAsync(new OrganizationId(other.Id), player.Id));
        Assert.Null(await Repository(context).GetByIdAsync(new OrganizationId(organization.Id), new PlayerId(Guid.NewGuid())));
    }

    [Fact]
    public async Task GetById_NullableColumns_MapToNull()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var row = new PlayerRow
        {
            Id = Guid.NewGuid(), OrganizationId = organization.Id, FirstName = "Ana", LastName = "Pérez", IsActive = true,
            CreatedAtUtc = Created, UpdatedAtUtc = Created,
        };
        await SeedAsync(db, row);
        await using var context = Context(db);

        var player = await Repository(context).GetByIdAsync(new OrganizationId(organization.Id), new PlayerId(row.Id));

        Assert.NotNull(player);
        Assert.Null(player.UserId);
        Assert.Null(player.Email);
        Assert.Null(player.Phone);
        Assert.Null(player.DocumentId);
        Assert.Null(player.BirthDate);
        Assert.Null(player.GenderId);
        Assert.Null(player.CategoryId);
        Assert.Null(player.Club);
        Assert.True(player.IsActive);
    }

    [Fact]
    public async Task GetByIds_ReturnsTheOrganizationsPlayers_SkippingMissingAndForeignIds()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var (first, second, foreign) = (NewPlayer(organization.Id, 1), NewPlayer(organization.Id, 2), NewPlayer(other.Id, 3));
        await SeedAsync(db, first, second, foreign);
        await using var context = Context(db);
        var repository = Repository(context);

        var players = await repository.GetByIdsAsync(
            new OrganizationId(organization.Id),
            [new PlayerId(first.Id), new PlayerId(second.Id), new PlayerId(first.Id), new PlayerId(foreign.Id), new PlayerId(Guid.NewGuid())]);

        Assert.Equal(new[] { first.Id, second.Id }.Order(), players.Select(p => p.Id.Value).Order());
        Assert.Empty(await repository.GetByIdsAsync(new OrganizationId(organization.Id), []));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.GetByIdsAsync(new OrganizationId(organization.Id), null!));
    }

    [Fact]
    public async Task Search_MatchesAnyNameEmailOrDocument_CaseInsensitive_OrderedAndPaged()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var rows = new[]
        {
            Named(organization.Id, "Zoe", "Alvarez", "zoe@example.test", null, true),
            Named(organization.Id, "Ana", "Alvarez", "ana@example.test", null, true),
            Named(organization.Id, "Ana", "Alvarez", "ana2@example.test", null, true),
            Named(organization.Id, "Bruno", "Diaz", "bruno@example.test", "AB-30111", true),
            Named(organization.Id, "Carla", "Gomez", "carla.alv@example.test", null, true),
            Named(organization.Id, "Dario", "Alvarado", "dario@example.test", null, false),
            Named(other.Id, "Ana", "Alvarez", "ana@example.test", null, true),
        };
        await SeedAsync(db, rows);
        await using var context = Context(db);
        var repository = Repository(context);
        var org = new OrganizationId(organization.Id);

        var byName = await repository.SearchAsync(new PlayerSearch(org, "  ALV  ", true, 1, 20));
        var byDocument = await repository.SearchAsync(new PlayerSearch(org, "ab-301", null, 1, 20));
        var inactive = await repository.SearchAsync(new PlayerSearch(org, null, false, 1, 20));
        var secondPage = await repository.SearchAsync(new PlayerSearch(org, "alv", null, 2, 2));

        var anas = rows.Where(r => r.FirstName == "Ana" && r.OrganizationId == organization.Id).OrderBy(r => r.Id.ToString()).Select(r => r.Id).ToList();
        Assert.Equal(anas.Append(rows[0].Id).Append(rows[4].Id), byName.Items.Select(p => p.Id.Value));
        Assert.Equal((1, 20, 4, 1), (byName.Page, byName.PageSize, byName.TotalCount, byName.TotalPages));
        Assert.Equal(rows[3].Id, Assert.Single(byDocument.Items).Id.Value);
        Assert.Equal(rows[5].Id, Assert.Single(inactive.Items).Id.Value);
        Assert.Equal([anas.Last(), rows[0].Id], secondPage.Items.Select(p => p.Id.Value));
        Assert.Equal((2, 2, 5, 3), (secondPage.Page, secondPage.PageSize, secondPage.TotalCount, secondPage.TotalPages));
    }

    [Fact]
    public async Task Search_BlankTextAndNoActivity_MatchAll_AndPagingIsNormalized()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        await SeedAsync(db, NewPlayer(organization.Id, 1), Named(organization.Id, "X", "Y", null, null, false));
        await using var context = Context(db);

        var page = await Repository(context).SearchAsync(new PlayerSearch(new OrganizationId(organization.Id), " ", null, 0, 5000));
        var empty = await Repository(context).SearchAsync(new PlayerSearch(new OrganizationId(Guid.NewGuid()), null, null, 1, 20));

        Assert.Equal((1, 200, 2), (page.Page, page.PageSize, page.TotalCount));
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(0, empty.TotalCount);
        Assert.Empty(empty.Items);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repository(context).SearchAsync(null!));
    }

    [Fact]
    public async Task Search_TextIsMatchedLiterally()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        await SeedAsync(db, Named(organization.Id, "Ana", "Perez", "ana@example.test", null, true));
        await using var context = Context(db);

        var page = await Repository(context).SearchAsync(new PlayerSearch(new OrganizationId(organization.Id), "a%z", null, 1, 20));

        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task FindByEmail_ComparesTheNormalizedEmail_AndBlankIsNull()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var row = Named(organization.Id, "Ana", "Perez", "ana+club_1@example.com", null, true);
        await SeedAsync(db, row);
        await using var context = Context(db);
        var repository = Repository(context);
        var org = new OrganizationId(organization.Id);

        Assert.Equal(row.Id, (await repository.FindByEmailAsync(org, "  Ana+Club_1@Example.com "))!.Id.Value);
        Assert.Null(await repository.FindByEmailAsync(org, "  "));
        Assert.Null(await repository.FindByEmailAsync(org, "other@example.com"));
        Assert.Null(await repository.FindByEmailAsync(new OrganizationId(Guid.NewGuid()), "ana+club_1@example.com"));
    }

    [Fact]
    public async Task FindByDocument_ComparesTheTrimmedDocumentExactly_AndBlankIsNull()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var row = Named(organization.Id, "Ana", "Perez", null, "30.111&222", true);
        await SeedAsync(db, row);
        await using var context = Context(db);
        var repository = Repository(context);
        var org = new OrganizationId(organization.Id);

        Assert.Equal(row.Id, (await repository.FindByDocumentAsync(org, " 30.111&222 "))!.Id.Value);
        Assert.Null(await repository.FindByDocumentAsync(org, "30.111"));
        Assert.Null(await repository.FindByDocumentAsync(org, ""));
    }

    [Fact]
    public async Task Add_StoresTheEmailLowercase_AndLeavesNothingTracked()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var player = Player.Reconstitute(
            new PlayerId(Guid.NewGuid()), new OrganizationId(organization.Id), null,
            new PlayerDetails("Ana", "Perez", "ANA@Example.COM", null, null, null, null, null, null), true, Created, Created);
        await using var context = Context(db);

        await Repository(context).AddAsync(player);

        Assert.Empty(context.ChangeTracker.Entries());
        await using var reader = Context(db);
        Assert.Equal("ana@example.com", (await reader.Players.SingleAsync(p => p.Id == player.Id.Value)).Email);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repository(context).AddAsync(null!));
    }

    [Theory]
    [InlineData("email", "players.email_taken")]
    [InlineData("document", "players.document_taken")]
    [InlineData("user", "players.user_taken")]
    public async Task Writes_UniqueViolations_AreConflictsWithThePlayerError(string column, string code)
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var user = User();
        await SeedAsync(db, user);
        var org = new OrganizationId(organization.Id);
        var existing = Player.Reconstitute(new PlayerId(Guid.NewGuid()), org, new UserId(user.Id),
            new PlayerDetails("Ana", "Perez", "ana@example.com", null, "30111222", null, null, null, null), true, Created, Created);
        var victim = Player.Reconstitute(new PlayerId(Guid.NewGuid()), org, null,
            new PlayerDetails("Bea", "Gomez", "bea@example.com", null, "40111222", null, null, null, null), true, Created, Created);
        await using var context = Context(db);
        await Repository(context).AddAsync(existing);
        await Repository(context).AddAsync(victim);
        var clash = Player.Reconstitute(new PlayerId(Guid.NewGuid()), org, column == "user" ? new UserId(user.Id) : null,
            new PlayerDetails("Cata", "Ruiz", column == "email" ? "ANA@example.com" : null, null, column == "document" ? "30111222" : null,
                null, null, null, null), true, Created, Created);
        var changed = Player.Reconstitute(victim.Id, org, clash.UserId,
            new PlayerDetails("Bea", "Gomez", clash.Email ?? "bea@example.com", null, clash.DocumentId ?? "40111222", null, null, null, null),
            true, Created, Updated);

        var added = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).AddAsync(clash));
        var updated = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).UpdateAsync(changed));

        Assert.Equal(code, added.Error.Code);
        Assert.Equal(code, updated.Error.Code);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null(await Repository(context).GetByIdAsync(org, clash.Id));
        Assert.Equal(Created, (await Repository(context).GetByIdAsync(org, victim.Id))!.UpdatedAtUtc);
    }

    [Fact]
    public async Task SameEmailAndDocument_InAnotherOrganization_AreAccepted()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var first = await OrganizationAsync(db);
        var second = await OrganizationAsync(db);
        await using var context = Context(db);
        var details = new PlayerDetails("Ana", "Perez", "ana@example.com", null, "30111222", null, null, null, null);

        await Repository(context).AddAsync(Player.Reconstitute(new PlayerId(Guid.NewGuid()), new OrganizationId(first.Id), null, details, true, Created, Created));
        await Repository(context).AddAsync(Player.Reconstitute(new PlayerId(Guid.NewGuid()), new OrganizationId(second.Id), null, details, true, Created, Created));

        Assert.Equal(2, await context.Players.CountAsync(
            p => p.Email == "ana@example.com" && (p.OrganizationId == first.Id || p.OrganizationId == second.Id)));
    }

    [Fact]
    public async Task Writes_OtherFailures_KeepTheProviderException()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var org = new OrganizationId(organization.Id);
        await using var context = Context(db);
        var stored = Sample(org, null);
        await Repository(context).AddAsync(stored);
        var unknownGender = new PlayerDetails("Ana", "Perez", null, null, null, null, Guid.NewGuid(), null, null);

        var add = await Assert.ThrowsAsync<DbUpdateException>(() => Repository(context).AddAsync(
            Player.Reconstitute(new PlayerId(Guid.NewGuid()), org, null, unknownGender, true, Created, Created)));
        var update = await Assert.ThrowsAsync<PostgresException>(() => Repository(context).UpdateAsync(
            Player.Reconstitute(stored.Id, org, null, unknownGender, true, Created, Created)));
        var duplicateId = await Assert.ThrowsAsync<DbUpdateException>(() => Repository(context).AddAsync(stored));

        Assert.IsType<PostgresException>(add.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, update.SqlState);
        Assert.Equal("players_pkey", ((PostgresException)duplicateId.InnerException!).ConstraintName);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Update_WritesEveryEditableColumn_ButNotIdentityOrCreation()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var user = User();
        await SeedAsync(db, user);
        var org = new OrganizationId(organization.Id);
        await using var context = Context(db);
        var original = Player.Reconstitute(new PlayerId(Guid.NewGuid()), org, null,
            new PlayerDetails("Ana", "Perez", null, null, null, null, null, null, null), true, Created, Created);
        await Repository(context).AddAsync(original);
        var edited = Player.Reconstitute(original.Id, org, new UserId(user.Id),
            new PlayerDetails("Anita", "Pérez", "Anita@Example.com", "+54 11", "30111222", new DateOnly(1990, 5, 1), Female, Fourth, "Club Norte"),
            false, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), Updated);

        await Repository(context).UpdateAsync(edited);

        var stored = (await Repository(context).GetByIdAsync(org, original.Id))!;
        Assert.Equal((new UserId(user.Id), "Anita", "Pérez", "anita@example.com"), (stored.UserId!.Value, stored.FirstName, stored.LastName, stored.Email));
        Assert.Equal(("+54 11", "30111222", "Club Norte"), (stored.Phone, stored.DocumentId, stored.Club));
        Assert.Equal((new DateOnly(1990, 5, 1), Female, Fourth), (stored.BirthDate!.Value, stored.GenderId!.Value, stored.CategoryId!.Value));
        Assert.False(stored.IsActive);
        Assert.Equal((Created, Updated), (stored.CreatedAtUtc, stored.UpdatedAtUtc));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Repository(context).UpdateAsync(null!));
    }

    [Fact]
    public async Task Update_PlayerOfAnotherOrganizationOrMissing_IsNotFound_AndUnchanged()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var row = NewPlayer(organization.Id, 1);
        await SeedAsync(db, row);
        await using var context = Context(db);
        var details = new PlayerDetails("Stolen", "Player", null, null, null, null, null, null, null);

        var foreign = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).UpdateAsync(
            Player.Reconstitute(new PlayerId(row.Id), new OrganizationId(other.Id), null, details, true, Created, Updated)));
        var missing = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).UpdateAsync(
            Player.Reconstitute(new PlayerId(Guid.NewGuid()), new OrganizationId(organization.Id), null, details, true, Created, Updated)));

        Assert.Same(PlayerErrors.NotFound, foreign.Error);
        Assert.Same(PlayerErrors.NotFound, missing.Error);
        Assert.Equal("First1", (await context.Players.AsNoTracking().SingleAsync(p => p.Id == row.Id)).FirstName);
    }

    [Fact]
    public async Task Add_PendingPlayer_StoresItsStatusAndPendingTime_AndUpdateKeepsThem()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var org = new OrganizationId(organization.Id);
        await using var context = Context(db);
        var pending = Player.CreatePendingApproval(
            new PlayerId(Guid.NewGuid()), org, new PlayerDetails("Eva", "Sol", null, null, null, null, null, null, null), Created).Value;
        await Repository(context).AddAsync(pending);

        var stored = (await Repository(context).GetByIdAsync(org, pending.Id))!;
        await Repository(context).UpdateAsync(Player.Reconstitute(
            pending.Id, org, null, new PlayerDetails("Evita", "Sol", null, null, null, null, null, null, null), true, Created, Updated));
        var updated = (await Repository(context).GetByIdAsync(org, pending.Id))!;

        Assert.Equal((PlayerStatus.PendingApproval, (DateTime?)Created), (stored.Status, stored.PendingSinceUtc));
        Assert.Equal(DateTimeKind.Utc, stored.PendingSinceUtc!.Value.Kind);
        Assert.Equal(("Evita", PlayerStatus.PendingApproval, (DateTime?)Created), (updated.FirstName, updated.Status, updated.PendingSinceUtc));
        Assert.Equal("pending_approval", (await context.Players.AsNoTracking().SingleAsync(p => p.Id == pending.Id.Value)).Status);
    }

    [Fact]
    public async Task SetStatus_WritesOnlyTheStatusPendingTimeAndUpdateTime()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var org = new OrganizationId(organization.Id);
        await using var context = Context(db);
        var pending = Player.CreatePendingApproval(
            new PlayerId(Guid.NewGuid()), org, new PlayerDetails("Eva", "Sol", null, null, null, null, null, null, null), Created).Value;
        await Repository(context).AddAsync(pending);
        var approved = (await Repository(context).GetByIdAsync(org, pending.Id))!;
        approved.Approve(Updated);
        var otherDetails = new PlayerDetails("Other", "Name", null, null, null, null, null, null, null);

        await Repository(context).SetStatusAsync(approved);
        var foreign = await Assert.ThrowsAsync<PersistenceConflictException>(() => Repository(context).SetStatusAsync(
            Player.Reconstitute(pending.Id, new OrganizationId(other.Id), null, otherDetails, true, Created, Updated, PlayerStatus.Rejected)));

        var stored = (await Repository(context).GetByIdAsync(org, pending.Id))!;
        Assert.Equal((PlayerStatus.Active, (DateTime?)null, Updated, "Eva", true), (stored.Status, stored.PendingSinceUtc, stored.UpdatedAtUtc, stored.FirstName, stored.IsActive));
        Assert.Same(PlayerErrors.NotFound, foreign.Error);
    }

    [Fact]
    public async Task Search_StatusFilter_KeepsOnlyThoseStatuses()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var rows = new[]
        {
            Named(organization.Id, "Ana", "Activa", null, null, true),
            Named(organization.Id, "Bea", "Pendiente", null, null, true, "pending_approval"),
            Named(organization.Id, "Eva", "Rechazada", null, null, true, "rejected"),
        };
        await SeedAsync(db, rows);
        await using var context = Context(db);
        var org = new OrganizationId(organization.Id);

        var open = await Repository(context).SearchAsync(new PlayerSearch(org, null, null, 1, 20, [PlayerStatus.Active, PlayerStatus.PendingApproval]));
        var all = await Repository(context).SearchAsync(new PlayerSearch(org, null, null, 1, 20));

        Assert.Equal(["Activa", "Pendiente"], open.Items.Select(p => p.LastName));
        Assert.Equal([PlayerStatus.Active, PlayerStatus.PendingApproval], open.Items.Select(p => p.Status));
        Assert.Equal(3, all.TotalCount);
    }

    [Fact]
    public async Task SearchApproved_IsAccentAndCaseInsensitive_OnActiveApprovedPlayersOfTheOrganization_Limited()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var other = await OrganizationAsync(db);
        var rows = new[]
        {
            Named(organization.Id, "José", "Pérez", "jose@example.test", "30111222", true),
            Named(organization.Id, "Jose", "Alonso", null, null, true),
            Named(organization.Id, "Josefina", "Zapata", null, null, true),
            Named(organization.Id, "José", "Inactivo", null, null, false),
            Named(organization.Id, "José", "Pendiente", null, null, true, "pending_approval"),
            Named(organization.Id, "José", "Rechazado", null, null, true, "rejected"),
            Named(other.Id, "José", "Ajeno", null, null, true),
        };
        await SeedAsync(db, rows);
        await using var context = Context(db);
        var org = new OrganizationId(organization.Id);

        var all = await Repository(context).SearchApprovedAsync(org, "JOSE", 8);
        var limited = await Repository(context).SearchApprovedAsync(org, "josé", 2);
        var display = await Repository(context).SearchApprovedAsync(org, "se pere", 8);

        Assert.Equal(["Alonso", "Pérez", "Zapata"], all.Select(p => p.LastName));
        Assert.Equal(["Alonso", "Pérez"], limited.Select(p => p.LastName));
        Assert.Equal(["Pérez"], display.Select(p => p.LastName));
        Assert.Empty(await Repository(context).SearchApprovedAsync(org, "   ", 8));
        // The email is read only so the public search can mask it; phone, document and birth date are never read
        Assert.Equal([null, "jose@example.test", null], all.Select(p => p.Email));
        Assert.All(all, p => Assert.Equal((null, null, (DateOnly?)null), (p.Phone, p.DocumentId, p.BirthDate)));
    }

    [Fact]
    public async Task Read_StoredStatusOutsideTheContract_IsRejected()
    {
        var db = await fixture.DatabaseForAsync(GetType());
        var organization = await OrganizationAsync(db);
        var row = Named(organization.Id, "Ana", "Gil", null, null, true, "approved");
        await SeedAsync(db, row);
        await using var context = Context(db);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Repository(context).GetByIdAsync(new OrganizationId(organization.Id), new PlayerId(row.Id)));

        Assert.Equal("Unknown stored player status 'approved'.", error.Message);
    }

    private static PlayerRepository Repository(ZonarHub.Infrastructure.Persistence.Relational.ZonarHubDbContext context) =>
        new(context, new NpgsqlDatabaseErrorClassifier());

    private static Player Sample(OrganizationId organization, UserId? user) => Player.Reconstitute(
        new PlayerId(Guid.NewGuid()),
        organization,
        user,
        new PlayerDetails("Ana", "Pérez", "ana@example.com", "+54 11", "30111222", new DateOnly(1990, 5, 1), Female, Fourth, "Club Norte"),
        isActive: false,
        Created,
        Updated);

    private static PlayerRow Named(Guid organizationId, string first, string last, string? email, string? document, bool isActive, string status = "active") => new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = organizationId,
        FirstName = first,
        LastName = last,
        Email = email,
        DocumentId = document,
        IsActive = isActive,
        Status = status,
        CreatedAtUtc = Created,
        UpdatedAtUtc = Created,
    };
}
