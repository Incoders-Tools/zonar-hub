using System.Text.Json;
using Microsoft.AspNetCore.Http;
using ZonarHub.ApiService.Endpoints.Admin.Catalog.Genders;
using ZonarHub.Application.Abstractions;
using ZonarHub.Tests.Application.PublicTournaments;

namespace ZonarHub.Tests.Api.Catalog;

/// <summary>
/// The genders catalog (Genders contract): every gender says whether players and tournaments may use it, and the admin
/// writes default both scopes to true when the body omits them.
/// </summary>
public class GendersEndpointTests
{
    private static readonly DateTime Stamp = new(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetAll_ExposesTheScopesOfEveryGender()
    {
        var genders = new WritableGenderRepository(FakeGenderRepository.Seeded(Stamp).Items);

        var items = Value<List<GenderResponse>>(await CatalogGendersEndpointsExtensions.GetAllAsync(genders, CancellationToken.None), 200);

        Assert.Equal(
            [("male", true, true), ("female", true, true), ("mixed", false, true), ("unspecified", true, false)],
            items.Select(g => (g.Key, g.AppliesToPlayers, g.AppliesToTournaments)));
    }

    [Fact]
    public async Task GetById_ExposesTheScopes()
    {
        var genders = new WritableGenderRepository(FakeGenderRepository.Seeded(Stamp).Items);

        var mixed = Value<GenderResponse>(
            await CatalogGendersEndpointsExtensions.GetByIdAsync(FakeGenderRepository.Mixed, genders, CancellationToken.None), 200);

        Assert.Equal((false, true), (mixed.AppliesToPlayers, mixed.AppliesToTournaments));
    }

    [Fact]
    public void WriteRequest_WithoutScopes_DefaultsBothToTrue()
    {
        var body = JsonSerializer.Deserialize<GenderWriteRequest>(
            """{ "name": "Otro", "key": "other", "isActive": true, "sortOrder": 5 }""", JsonSerializerOptions.Web)!;

        Assert.Equal((true, true), (body.AppliesToPlayers, body.AppliesToTournaments));
    }

    [Fact]
    public async Task Create_StoresTheScopes()
    {
        var genders = new WritableGenderRepository([]);

        var result = await CatalogGendersEndpointsExtensions.CreateAsync(
            new GenderWriteRequest("Otro", "other", true, 5, AppliesToPlayers: true, AppliesToTournaments: false), genders, CancellationToken.None);

        var created = Value<GenderResponse>(result, 201);
        Assert.Equal((true, false), (created.AppliesToPlayers, created.AppliesToTournaments));
        Assert.Equal((true, false), (genders.Items.Single().AppliesToPlayers, genders.Items.Single().AppliesToTournaments));
    }

    [Fact]
    public async Task Update_ReplacesTheScopes()
    {
        var genders = new WritableGenderRepository(FakeGenderRepository.Seeded(Stamp).Items);

        var result = await CatalogGendersEndpointsExtensions.UpdateAsync(
            FakeGenderRepository.Mixed,
            new GenderWriteRequest("Mixto", "mixed", true, 3, AppliesToPlayers: true, AppliesToTournaments: false),
            genders,
            CancellationToken.None);

        var updated = Value<GenderResponse>(result, 200);
        Assert.Equal((true, false), (updated.AppliesToPlayers, updated.AppliesToTournaments));
        var stored = genders.Items.Single(g => g.Id == FakeGenderRepository.Mixed);
        Assert.Equal((true, false), (stored.AppliesToPlayers, stored.AppliesToTournaments));
    }

    private static T Value<T>(IResult result, int status)
    {
        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        return Assert.IsType<T>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
    }

    /// <summary>Genders by id that accept writes, as the catalog repository stores them.</summary>
    private sealed class WritableGenderRepository(IEnumerable<GenderDto> seed) : IGenderRepository
    {
        public List<GenderDto> Items { get; } = [.. seed];

        public Task<IReadOnlyList<GenderDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GenderDto>>(Items.OrderBy(g => g.SortOrder).ToList());

        public Task<GenderDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(g => g.Id == id));

        public Task<GenderDto> AddAsync(GenderDto gender, CancellationToken cancellationToken = default)
        {
            Items.Add(gender);
            return Task.FromResult(gender);
        }

        public Task<GenderDto?> UpdateAsync(Guid id, GenderDto gender, CancellationToken cancellationToken = default)
        {
            var index = Items.FindIndex(g => g.Id == id);
            if (index < 0)
                return Task.FromResult<GenderDto?>(null);

            Items[index] = gender with { Id = id };
            return Task.FromResult<GenderDto?>(Items[index]);
        }

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
