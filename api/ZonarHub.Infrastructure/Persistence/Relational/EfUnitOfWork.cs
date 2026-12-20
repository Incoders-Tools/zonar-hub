using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// Commits every change tracked in the request's <see cref="ZonarHubDbContext"/> in one database transaction:
/// either all of them are stored or none is.
/// </summary>
internal sealed class EfUnitOfWork(ZonarHubDbContext context) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
