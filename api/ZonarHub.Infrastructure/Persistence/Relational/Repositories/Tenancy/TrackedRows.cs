using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// Turns writes that the former adapter queued until <c>IUnitOfWork.SaveChangesAsync</c> (update by id, delete by id,
/// delete-then-insert replacement) into changes tracked by the request's <see cref="ZonarHubDbContext"/>, so they are
/// committed in one transaction. Each helper starts from the rows the context already tracks, so several writes to the
/// same rows in one unit of work end in the state the former queue produced.
/// </summary>
internal static class TrackedRows
{
    /// <summary>
    /// Writes every column of <paramref name="row"/> except the key and the <paramref name="preserved"/> properties.
    /// An update after a delete of the same row in this unit of work changes nothing, as the queued update matched no row.
    /// </summary>
    public static void Update<TRow>(DbContext context, TRow row, Func<TRow, bool> isSameRow, params string[] preserved)
        where TRow : class
    {
        var tracked = Find(context, isSameRow);
        if (tracked is null)
        {
            var entry = context.Attach(row);
            foreach (var property in entry.Properties)
            {
                if (!property.Metadata.IsPrimaryKey() && !preserved.Contains(property.Metadata.Name))
                {
                    property.IsModified = true;
                }
            }

            return;
        }

        if (tracked.State == EntityState.Deleted)
        {
            return;
        }

        var kept = preserved.ToDictionary(name => name, name => tracked.Property(name).CurrentValue);
        tracked.CurrentValues.SetValues(row);
        foreach (var (name, value) in kept)
        {
            tracked.Property(name).CurrentValue = value;
        }
    }

    /// <summary>
    /// Deletes the row identified by <paramref name="keyOnlyRow"/>; a row added in this unit of work is simply discarded.
    /// </summary>
    public static void Remove<TRow>(DbContext context, TRow keyOnlyRow, Func<TRow, bool> isSameRow)
        where TRow : class
    {
        var tracked = Find(context, isSameRow);
        if (tracked is null)
        {
            context.Remove(keyOnlyRow);
            return;
        }

        Discard(tracked);
    }

    /// <summary>
    /// Discards the tracked row matching <paramref name="isSameRow"/>; returns <c>false</c> when none is tracked.
    /// </summary>
    public static bool TryDiscard<TRow>(DbContext context, Func<TRow, bool> isSameRow)
        where TRow : class
    {
        var tracked = Find(context, isSameRow);
        if (tracked is null)
        {
            return false;
        }

        Discard(tracked);
        return true;
    }

    /// <summary>
    /// Makes the rows selected by <paramref name="owner"/> exactly <paramref name="desired"/>: rows no longer wanted are
    /// deleted, new ones added, and rows kept are refreshed in place, because the same key cannot be deleted and
    /// inserted in one tracked transaction.
    /// </summary>
    public static async Task ReplaceAsync<TRow>(
        DbContext context,
        Expression<Func<TRow, bool>> owner,
        IReadOnlyList<TRow> desired,
        Func<TRow, object> key,
        Action<TRow, TRow>? refresh,
        CancellationToken cancellationToken)
        where TRow : class
    {
        await context.Set<TRow>().Where(owner).LoadAsync(cancellationToken);

        var isOwned = owner.Compile();
        var remaining = desired.ToDictionary(key);
        foreach (var entry in context.ChangeTracker.Entries<TRow>().Where(e => isOwned(e.Entity)).ToList())
        {
            if (remaining.Remove(key(entry.Entity), out var wanted))
            {
                refresh?.Invoke(entry.Entity, wanted);
                if (entry.State == EntityState.Deleted)
                {
                    entry.State = EntityState.Modified;
                }
            }
            else
            {
                Discard(entry);
            }
        }

        context.Set<TRow>().AddRange(remaining.Values);
    }

    private static EntityEntry<TRow>? Find<TRow>(DbContext context, Func<TRow, bool> isSameRow)
        where TRow : class =>
        context.ChangeTracker.Entries<TRow>().FirstOrDefault(e => isSameRow(e.Entity));

    private static void Discard(EntityEntry entry) =>
        entry.State = entry.State == EntityState.Added ? EntityState.Detached : EntityState.Deleted;
}
