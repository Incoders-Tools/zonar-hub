using ZonarHub.Application.Features.Complexes.Create;
using ZonarHub.Application.Features.Complexes.Delete;
using ZonarHub.Application.Features.Complexes.GetAll;
using ZonarHub.Application.Features.Complexes.Update;
using ZonarHub.Application.Features.Courts.Create;
using ZonarHub.Application.Features.Courts.Delete;
using ZonarHub.Application.Features.Courts.GetAll;
using ZonarHub.Application.Features.Courts.GetByComplexId;
using ZonarHub.Application.Features.Courts.GetById;
using ZonarHub.Application.Features.Courts.Update;
using ZonarHub.Domain.Complexes;
using ZonarHub.Domain.Courts;
using ZonarHub.Domain.Organizations;
using ZonarHub.Domain.Users;
using ZonarHub.Infrastructure.Persistence.InMemory;
using ZonarHub.Tests.Application.AdminUsers;

namespace ZonarHub.Tests.Application.Complexes;

/// <summary>
/// Wires the real complex and court handlers to in-memory stores and the shared users/organizations harness, so the
/// organization access rule runs against real callers and organizations.
/// </summary>
internal sealed class ComplexesTestHarness
{
    public static readonly DateTime DefaultNow = new(2026, 5, 1, 8, 0, 0, DateTimeKind.Utc);

    public ComplexesTestHarness()
    {
        Users = new AdminUsersTestHarness(DefaultNow);
        Store = new InMemoryComplexStore();
        Complexes = new InMemoryComplexRepository(Store);
        Courts = new InMemoryCourtRepository(new InMemoryCourtStore());
        UnitOfWork = new RecordingInMemoryUnitOfWork();
        var (currentUser, users, organizations) = (Users.CurrentUser, Users.Users, Users.Organizations);

        Create = new CreateComplexHandler(currentUser, users, organizations, Complexes, UnitOfWork);
        Update = new UpdateComplexHandler(currentUser, users, organizations, Complexes);
        Delete = new DeleteComplexHandler(currentUser, users, organizations, Complexes);
        List = new GetComplexesHandler(currentUser, users, organizations, Complexes);

        CreateCourt = new CreateCourtHandler(currentUser, users, organizations, Courts, Complexes, UnitOfWork, Users.Clock);
        UpdateCourt = new UpdateCourtHandler(currentUser, users, organizations, Courts, Complexes, UnitOfWork);
        DeleteCourt = new DeleteCourtHandler(currentUser, users, organizations, Courts, Complexes, UnitOfWork);
        GetCourt = new GetCourtByIdHandler(currentUser, users, organizations, Courts, Complexes);
        ListCourts = new GetCourtsByComplexIdHandler(currentUser, users, organizations, Courts, Complexes);
        ListAllCourts = new GetAllCourtsHandler(currentUser, users, organizations, Courts, Complexes);
    }

    public AdminUsersTestHarness Users { get; }
    public InMemoryComplexStore Store { get; }
    public InMemoryComplexRepository Complexes { get; }
    public InMemoryCourtRepository Courts { get; }
    public RecordingInMemoryUnitOfWork UnitOfWork { get; }
    public CreateComplexHandler Create { get; }
    public UpdateComplexHandler Update { get; }
    public DeleteComplexHandler Delete { get; }
    public GetComplexesHandler List { get; }
    public CreateCourtHandler CreateCourt { get; }
    public UpdateCourtHandler UpdateCourt { get; }
    public DeleteCourtHandler DeleteCourt { get; }
    public GetCourtByIdHandler GetCourt { get; }
    public GetCourtsByComplexIdHandler ListCourts { get; }
    public GetAllCourtsHandler ListAllCourts { get; }

    /// <summary>Seeds an active caller with the given role and tenant and signs it in.</summary>
    public async Task<User> AuthenticateAsync(UserRole role, Guid? tenantId)
    {
        var caller = await Users.SeedUserAsync(role, tenantId, $"caller-{Guid.NewGuid():N}@zonarhub.dev", "Caller");
        Users.CurrentUser.Authenticate(caller.Id.Value, caller.Email);
        return caller;
    }

    public Task<Organization> SeedOrganizationAsync(Guid tenantId, string name = "Org") =>
        Users.SeedOrganizationAsync(tenantId, name);

    public async Task<Complex> SeedComplexAsync(Organization organization, string name = "Venue")
    {
        var complex = Complex.Create(ComplexId.New(), organization.Id, name, null, "Address", null, null, 0, 0,
            null, null, null, DefaultNow).Value;
        await Complexes.AddAsync(complex);
        return complex;
    }

    public async Task<Court> SeedCourtAsync(Complex complex, string name = "Court 1")
    {
        var court = Court.Create(CourtId.New(), complex.Id, name, DefaultNow).Value;
        await Courts.AddAsync(court);
        return court;
    }
}
