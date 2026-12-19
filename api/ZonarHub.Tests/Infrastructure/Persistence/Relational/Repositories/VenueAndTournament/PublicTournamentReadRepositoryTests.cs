using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;
using ZonarHub.Infrastructure.Persistence.Relational.Rows;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The public showcase against PostgreSQL: only public, active, non-cancelled tournaments with a slug, from every
/// organization, ordered by start date then name and limited in the store, with sport, complex and organization.
/// The list test owns the earliest start dates of this class database, so rows of other tests never precede them.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class PublicTournamentReadRepositoryTests(PostgreSqlFixture fixture)
{
    private static readonly DateOnly First = new(1990, 1, 1);

    [Fact]
    public async Task List_ReturnsTheShowcaseOnly_OrderedByStartDateThenName_AndLimited()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var other = await VenueData.OrganizationAsync(connection);
        var late = Visible(organization.Id, First.AddDays(2), "Late");
        var bravo = Visible(other.Id, First.AddDays(1), "Bravo");
        bravo.Status = null;
        var alpha = Visible(organization.Id, First.AddDays(1), "Alpha");
        var notPublic = Visible(organization.Id, First, "Not public");
        notPublic.IsPublic = false;
        var inactive = Visible(organization.Id, First, "Inactive");
        inactive.IsActive = false;
        var withoutSlug = Visible(organization.Id, First, "Without slug");
        withoutSlug.PublicSlug = null;
        var cancelled = Visible(organization.Id, First, "Cancelled");
        cancelled.Status = "cancelled";
        await VenueData.StoreAsync(connection, late, bravo, alpha, notPublic, inactive, withoutSlug, cancelled);
        await using var context = VenueData.Context(connection);
        var repository = new PublicTournamentReadRepository(context);

        var three = await repository.ListAsync(3);
        var two = await repository.ListAsync(2);
        var all = await repository.ListAsync(1000);

        Assert.Equal(["Alpha", "Bravo", "Late"], three.Select(t => t.Name));
        Assert.Equal(["Alpha", "Bravo"], two.Select(t => t.Name));
        Assert.Null(three[1].Status);
        Assert.DoesNotContain(all, t => t.Id == notPublic.Id || t.Id == inactive.Id || t.Id == withoutSlug.Id || t.Id == cancelled.Id);
    }

    [Fact]
    public async Task BySlug_MapsTheTournamentSportComplexAndOrganization()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = TestRows.Organization();
        organization.DisplayName = "Club Norte";
        organization.LogoUrl = "https://cdn.example/logo.png";
        organization.Description = "Padel club";
        organization.PublicProfileEnabled = true;
        organization.WebsiteUrl = "https://club.example";
        organization.InstagramUrl = "https://instagram.com/club";
        organization.FacebookUrl = " ";
        organization.TiktokUrl = "https://tiktok.com/@club";
        organization.YoutubeUrl = "https://youtube.com/@club";
        organization.WhatsappPhone = "+5491122334455";
        organization.ContactEmail = "hola@club.example";
        var complex = VenueData.Complex(organization.Id, "Complejo Norte");
        complex.Address = "Av. 742";
        var row = Visible(organization.Id, new DateOnly(2030, 11, 20), "Open Norte");
        row.ComplexId = complex.Id;
        row.Description = "Summer open";
        row.Rules = "Best of three";
        row.RegistrationStartDate = new DateOnly(2030, 11, 1);
        row.RegistrationEndDate = new DateOnly(2030, 11, 15);
        row.CategoryId = Guid.NewGuid();
        row.GenderId = Guid.NewGuid();
        row.ModalityId = Guid.NewGuid();
        row.MaxPairs = 32;
        row.ImageUrl = "https://cdn.example/t.png";
        row.CoverImageUrl = "https://cdn.example/cover.png";
        row.RegistrationFeePerPair = 25000m;
        row.PrizeMoney = 500000m;
        await VenueData.StoreAsync(connection, organization, complex, row);
        await using var context = VenueData.Context(connection);

        var item = await new PublicTournamentReadRepository(context).GetBySlugAsync(row.PublicSlug!);

        Assert.NotNull(item);
        Assert.Equal(
            (row.Id, row.PublicSlug!, "Open Norte", "Summer open", "Best of three", "registration_open"),
            (item.Id, item.Slug, item.Name, item.Description, item.Rules, item.Status));
        Assert.Equal(
            (new DateOnly(2030, 11, 20), new DateOnly(2030, 11, 22), (DateOnly?)new DateOnly(2030, 11, 1), (DateOnly?)new DateOnly(2030, 11, 15)),
            (item.StartDate, item.EndDate, item.RegistrationStartDate, item.RegistrationEndDate));
        Assert.Equal((row.CategoryId, row.GenderId, row.ModalityId, (int?)32), (item.CategoryId, item.GenderId, item.ModalityId, item.MaxPairs));
        Assert.Equal(
            ("https://cdn.example/t.png", "https://cdn.example/cover.png", (decimal?)25000m, (decimal?)500000m),
            (item.ImageUrl, item.CoverImageUrl, item.RegistrationFeePerPair, item.PrizeMoney));
        Assert.Equal(new PublicSportRecord("padel", "Padel", "padel", "svg"), item.Sport);
        Assert.Equal(new PublicComplexRecord("Complejo Norte", "Av. 742"), item.Complex);
        var owner = item.Organization!;
        Assert.Equal(
            ("Club Norte", "https://cdn.example/logo.png", "Padel club", "circuito", true),
            (owner.DisplayName, owner.LogoUrl, owner.Description, owner.Type, owner.IsActive));
        Assert.True(owner.Profile.Enabled);
        Assert.Equal("https://club.example", owner.Profile.WebsiteUrl);
        Assert.Equal("https://instagram.com/club", owner.Profile.InstagramUrl);
        Assert.Null(owner.Profile.FacebookUrl);
        Assert.Equal("https://tiktok.com/@club", owner.Profile.TiktokUrl);
        Assert.Equal("https://youtube.com/@club", owner.Profile.YoutubeUrl);
        Assert.Equal("+5491122334455", owner.Profile.WhatsappPhone);
        Assert.Equal("hola@club.example", owner.Profile.ContactEmail);
    }

    [Fact]
    public async Task BySlug_TournamentWithoutComplex_HasNoComplex()
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var row = Visible(organization.Id, new DateOnly(2031, 1, 1), "No venue");
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);

        var item = await new PublicTournamentReadRepository(context).GetBySlugAsync(row.PublicSlug!);

        Assert.Null(item!.Complex);
        Assert.NotNull(item.Sport);
        Assert.False(item.Organization!.Profile.Enabled);
    }

    [Theory]
    [InlineData("not public")]
    [InlineData("inactive")]
    [InlineData("cancelled")]
    [InlineData("unknown slug")]
    [InlineData("other case")]
    public async Task BySlug_TournamentOutsideTheShowcase_ReturnsNull(string reason)
    {
        var connection = await fixture.DatabaseForAsync(GetType());
        var organization = await VenueData.OrganizationAsync(connection);
        var row = Visible(organization.Id, new DateOnly(2031, 2, 1), "Hidden");
        row.IsPublic = reason != "not public";
        row.IsActive = reason != "inactive";
        row.Status = reason == "cancelled" ? "cancelled" : row.Status;
        await VenueData.StoreAsync(connection, row);
        await using var context = VenueData.Context(connection);
        var slug = reason switch
        {
            "unknown slug" => "missing-" + Guid.NewGuid().ToString("N")[..8],
            "other case" => row.PublicSlug!.ToUpperInvariant(),
            _ => row.PublicSlug!,
        };

        Assert.Null(await new PublicTournamentReadRepository(context).GetBySlugAsync(slug));
    }

    private static TournamentRow Visible(Guid organizationId, DateOnly start, string name)
    {
        var row = TestRows.Tournament(organizationId, [Guid.NewGuid()]);
        row.Name = name;
        row.StartDate = start;
        row.EndDate = start.AddDays(2);
        row.IsPublic = true;
        row.PublicSlug = "open-" + Guid.NewGuid().ToString("N")[..12];
        row.Status = "registration_open";
        row.RegistrationFeePerPair = null;
        return row;
    }
}
