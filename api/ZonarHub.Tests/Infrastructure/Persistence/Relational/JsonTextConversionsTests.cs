using Microsoft.EntityFrameworkCore;
using ZonarHub.Infrastructure.Persistence.Relational;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[Collection(PostgreSqlCollection.Name)]
public sealed class JsonTextConversionsTests(PostgreSqlFixture fixture)
{
    private static readonly Guid First = Guid.Parse("8a6f4c1e-0000-4000-8000-000000000001");
    private static readonly Guid Second = Guid.Parse("8a6f4c1e-0000-4000-8000-000000000002");

    [Fact]
    public void GuidList_IsStoredAsAJsonArray_AndReadBack()
    {
        var converter = JsonTextConversions.GuidListConverter;

        var text = converter.ConvertToProvider(new List<Guid> { First, Second });

        Assert.Equal($"[\"{First}\",\"{Second}\"]", text);
        Assert.Equal([First, Second], (List<Guid>)converter.ConvertFromProvider(text)!);
        Assert.Empty((List<Guid>)converter.ConvertFromProvider("[]")!);
        Assert.Empty((List<Guid>)converter.ConvertFromProvider("null")!);
    }

    [Fact]
    public void GuidListComparer_ComparesByValue_AndSnapshotsACopy()
    {
        var comparer = JsonTextConversions.GuidListComparer;
        List<Guid> original = [First, Second];

        var snapshot = comparer.Snapshot(original);
        original.Add(Guid.Empty);

        Assert.True(comparer.Equals([First, Second], [First, Second]));
        Assert.False(comparer.Equals([First, Second], [Second, First]));
        Assert.Equal(comparer.GetHashCode([First, Second]), comparer.GetHashCode([First, Second]));
        Assert.Equal([First, Second], snapshot);
    }

    [Fact]
    public void JsonDocument_IsStoredAsItsRawText_AndComparedByText()
    {
        var converter = JsonTextConversions.JsonElementConverter;
        var comparer = JsonTextConversions.JsonElementComparer;
        var element = TestRows.Json("""{"version":1,"names":["a","b"]}""");

        var text = (string)converter.ConvertToProvider(element)!;
        var readBack = TestRows.Json(text);

        Assert.Equal("""{"version":1,"names":["a","b"]}""", text);
        Assert.True(comparer.Equals(element, (System.Text.Json.JsonElement)converter.ConvertFromProvider(text)!));
        Assert.False(comparer.Equals(element, TestRows.Json("""{"version":2}""")));
        Assert.Equal(comparer.GetHashCode(element), comparer.GetHashCode(readBack));
        Assert.Equal(text, comparer.Snapshot(element).GetRawText());
    }

    [Fact]
    public async Task PostgreSql_RoundTripsIdListsAndJsonDocuments_AndTracksInPlaceListChanges()
    {
        var connectionString = await fixture.DatabaseForAsync(GetType());
        var organization = TestRows.Organization();
        var tournament = TestRows.Tournament(organization.Id, [First]);
        var draw = TestRows.Draw(tournament.Id, organization.Id, """{"version":1,"thirdPlace":true}""");
        await using (var context = PostgreSqlFixture.CreateContext(connectionString))
        {
            context.AddRange(organization, tournament, draw);
            await context.SaveChangesAsync();

            tournament.SelectedCourtIds.Add(Second);
            await context.SaveChangesAsync();
        }

        await using var reader = PostgreSqlFixture.CreateContext(connectionString);
        var storedTournament = await reader.Tournaments.SingleAsync(t => t.Id == tournament.Id);
        var storedDraw = await reader.TournamentDraws.SingleAsync(d => d.Id == draw.Id);

        Assert.Equal([First, Second], storedTournament.SelectedCourtIds);
        Assert.Equal(1234.56m, storedTournament.RegistrationFeePerPair);
        Assert.Equal("""{"version":1,"thirdPlace":true}""", storedDraw.Options.GetRawText());
        Assert.True(storedDraw.Structure.TryGetProperty("phases", out _));
    }
}
