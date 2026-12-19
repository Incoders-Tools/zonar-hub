using Microsoft.EntityFrameworkCore;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Catalog;

/// <summary>
/// Shared row operations of the catalog repositories: the change tracking that <c>IUnitOfWork</c> commits, the
/// writes that run at once, and the list filters and paging the former PostgREST queries applied.
/// </summary>
internal static class CatalogRowWrites
{
    /// <summary>
    /// Inserts <paramref name="row"/> now and stops tracking it, so a refused insert is not retried by a later save.
    /// </summary>
    internal static async Task InsertNowAsync<TRow>(this ZonarHubDbContext context, TRow row, CancellationToken cancellationToken)
        where TRow : class
    {
        var entry = context.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <summary>
    /// Tracks an update of only <paramref name="columns"/> of the row with <paramref name="key"/>; when the scope
    /// already tracks that row, its values are changed instead.
    /// </summary>
    internal static void TrackPatch<TRow, TKey>(this ZonarHubDbContext context, TKey key, TRow row, params string[] columns)
        where TRow : class
    {
        var tracked = context.Set<TRow>().Local.FindEntry(key);
        if (tracked is null)
        {
            var attached = context.Attach(row);
            foreach (var column in columns)
            {
                attached.Property(column).IsModified = true;
            }

            return;
        }

        foreach (var column in columns)
        {
            var property = tracked.Property(column);
            property.CurrentValue = property.Metadata.PropertyInfo!.GetValue(row);
        }
    }

    /// <summary>
    /// Tracks the deletion of the row with <paramref name="key"/>; a row added in this scope is simply forgotten.
    /// </summary>
    internal static void TrackDelete<TRow, TKey>(this ZonarHubDbContext context, TKey key, Func<TRow> keyOnlyRow)
        where TRow : class
    {
        var tracked = context.Set<TRow>().Local.FindEntry(key);
        context.Remove(tracked is null ? keyOnlyRow() : tracked.Entity);
    }

    /// <summary>
    /// The lowercase search term of a case-insensitive "contains" filter, or <see langword="null"/> when there is
    /// nothing to search: like the former PostgREST filter, <c>*</c> and <c>%</c> are dropped and the term is trimmed.
    /// </summary>
    internal static string? ContainsTerm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var sanitized = value
            .Replace("*", string.Empty, StringComparison.Ordinal)
            .Replace("%", string.Empty, StringComparison.Ordinal)
            .Trim();

        return sanitized.Length == 0 ? null : sanitized.ToLowerInvariant();
    }

    /// <summary>
    /// One page of an ordered query; <see cref="int.MaxValue"/> as page size means every row.
    /// </summary>
    internal static IQueryable<TRow> Page<TRow>(this IQueryable<TRow> query, int page, int pageSize) =>
        pageSize == int.MaxValue
            ? query
            : query.Skip(Math.Max(0, page - 1) * pageSize).Take(pageSize);
}
