using ZonarHub.Application.Features.Complexes.Create;
using ZonarHub.Application.Features.Complexes.GetAll;
using ZonarHub.Domain.Users;

namespace ZonarHub.Tests.Application.Complexes;

public class ComplexLifecycleTests
{
    [Fact]
    public async Task Create_PersistsComplexAndCommitsUnitOfWork()
    {
        var (h, organizationId) = await SignedInAsync();

        var created = await h.Create.Handle(
            new CreateComplexCommand(
                organizationId,
                "Sample Venue",
                "sample",
                "123 Court Street",
                "Buenos Aires",
                "First venue",
                1,
                1,
                null,
                null,
                null),
            CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal("Sample Venue", created.Value.Name);

        // Regression guard: when the handler calls AddAsync against a
        // repository that enqueues writes (the EF Core pattern), it MUST
        // also flush the unit of work. Without this assertion the
        // "complex returned 201 but never reached the DB" bug slips
        // through because the in-memory repo writes synchronously.
        Assert.True(h.UnitOfWork.SaveCount >= 1, "CreateComplexHandler debe llamar a IUnitOfWork.SaveChangesAsync");

        var listed = await h.List.Handle(new GetComplexesQuery(organizationId), CancellationToken.None);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value);
        Assert.Equal(created.Value.Id, listed.Value[0].Id);
    }

    [Fact]
    public async Task List_AfterCreate_ReturnsPersistedComplex()
    {
        var (h, organizationId) = await SignedInAsync();

        await h.Create.Handle(
            new CreateComplexCommand(
                organizationId, "Venue One", "venue-one", "Addr 1",
                null, null, 1, 1, null, null, null),
            CancellationToken.None);

        await h.Create.Handle(
            new CreateComplexCommand(
                organizationId, "Venue Two", "venue-two", "Addr 2",
                null, null, 2, 2, null, null, null),
            CancellationToken.None);

        var listed = await h.List.Handle(new GetComplexesQuery(organizationId), CancellationToken.None);
        Assert.True(listed.IsSuccess);
        Assert.Equal(2, listed.Value.Count);
    }

    [Fact]
    public async Task List_DifferentOrganization_DoesNotLeakRows()
    {
        var (h, organizationId) = await SignedInAsync();

        await h.Create.Handle(
            new CreateComplexCommand(
                organizationId, "Venue", "venue", "Addr",
                null, null, 1, 1, null, null, null),
            CancellationToken.None);

        var otherOrg = await h.SeedOrganizationAsync(Guid.NewGuid(), "Other Org");
        var listed = await h.List.Handle(new GetComplexesQuery(otherOrg.Id.Value), CancellationToken.None);

        Assert.True(listed.IsSuccess);
        Assert.Empty(listed.Value);
    }

    private static async Task<(ComplexesTestHarness Harness, Guid OrganizationId)> SignedInAsync()
    {
        var h = new ComplexesTestHarness();
        var organization = await h.SeedOrganizationAsync(Guid.NewGuid());
        await h.AuthenticateAsync(UserRole.SystemAdmin, tenantId: null);
        return (h, organization.Id.Value);
    }
}
