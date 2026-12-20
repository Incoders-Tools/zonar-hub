namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.Tenancy;

/// <summary>
/// Normalizes free-text search input for case-insensitive "contains" filters.
/// </summary>
internal static class SearchText
{
    /// <summary>
    /// The lowercase needle, or <c>null</c> when there is nothing to search for. <c>*</c> and <c>%</c> are dropped,
    /// as the former adapter did before building its pattern; the remaining text is matched literally.
    /// </summary>
    public static string? ContainsNeedle(string? value)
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
}
