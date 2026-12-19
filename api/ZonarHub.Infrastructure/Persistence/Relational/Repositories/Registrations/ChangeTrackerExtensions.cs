using Microsoft.EntityFrameworkCore;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Registrations;

internal static class ChangeTrackerExtensions
{
    /// <summary>
    /// Stops tracking every <typeparamref name="TRow"/>. The registration repositories write immediately, so after a write
    /// (stored or refused) none of their rows stays in the request's context for a later unit of work to save again.
    /// </summary>
    public static void DetachAll<TRow>(this DbContext context)
        where TRow : class
    {
        foreach (var entry in context.ChangeTracker.Entries<TRow>().ToList())
            entry.State = EntityState.Detached;
    }
}
