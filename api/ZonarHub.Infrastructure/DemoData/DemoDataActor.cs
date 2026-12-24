using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.DemoData;

/// <summary>
/// The identity the demo data seeding acts as: an existing, active system administrator (preferably the one from
/// <c>Bootstrap:SystemAdmin:Email</c>), so the admin use cases apply their tenant rule exactly as for that user.
/// </summary>
internal sealed class DemoDataActor(Guid userId) : ICurrentUser
{
    public bool IsAuthenticated => true;

    public Guid? UserId => userId;

    public string? Email => null;

    public Guid? OrganizationId => null;
}
