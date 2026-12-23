using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Application.Features.Courts.GetByComplexId;
using ZonarHub.Application.Features.Courts.GetById;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Users;
using ZonarHub.Tests.Application.Complexes;
using Xunit;

namespace ZonarHub.Tests.Application.Courts;

public class CourtConfigurationReadTests
{
    [Theory]
    [InlineData("GetAll", true)]
    [InlineData("GetById", true)]
    [InlineData("GetByComplexId", true)]
    [InlineData("GetAll", false)]
    [InlineData("GetById", false)]
    [InlineData("GetByComplexId", false)]
    public async Task ReadProjectsCourtConfiguration(string route, bool configured)
    {
        var h = new ComplexesTestHarness();
        var organization = await h.SeedOrganizationAsync(Guid.NewGuid());
        var complex = await h.SeedComplexAsync(organization);
        await h.AuthenticateAsync(UserRole.SystemAdmin, tenantId: null);
        var id = new CourtId(Guid.NewGuid());
        var complexId = complex.Id;
        var sportIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var created = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var court = configured
            ? Court.Reconstitute(id, complexId, "Court", true, created, true, "hard", sportIds)
            : Court.Reconstitute(id, complexId, "Court", true, created);
        var repository = new StubRepository(court);
        var (currentUser, users, organizations) = (h.Users.CurrentUser, h.Users.Users, h.Users.Organizations);

        CourtDto dto = route switch
        {
            "GetAll" => Assert.Single((await new GetAllCourtsHandler(currentUser, users, organizations, repository, h.Complexes).Handle(new GetAllCourtsQuery(), CancellationToken.None)).Value),
            "GetById" => (await new GetCourtByIdHandler(currentUser, users, organizations, repository, h.Complexes).Handle(new GetCourtByIdQuery(id.Value), CancellationToken.None)).Value,
            _ => Assert.Single((await new GetCourtsByComplexIdHandler(currentUser, users, organizations, repository, h.Complexes).Handle(new GetCourtsByComplexIdQuery(complexId.Value), CancellationToken.None)).Value)
        };

        Assert.Equal(id.Value, dto.Id);
        Assert.Equal(complexId.Value, dto.ComplexId);
        Assert.Equal(configured, dto.IsIndoor);
        Assert.Equal(configured ? "hard" : null, dto.SurfaceType);
        Assert.Equal(configured ? sportIds : [], dto.SportIds);
    }

    private sealed class StubRepository(Court court) : ICourtRepository
    {
        public Task<IReadOnlyList<Court>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Court>>([court]);
        public Task<Court?> GetByIdAsync(CourtId id, CancellationToken cancellationToken = default) => Task.FromResult<Court?>(court);
        public Task<IReadOnlyList<Court>> ListByComplexIdAsync(ComplexId id, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Court>>([court]);
        public Task AddAsync(Court value, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Update(Court value) => throw new NotSupportedException();
        public void Remove(Court value) => throw new NotSupportedException();
    }
}
