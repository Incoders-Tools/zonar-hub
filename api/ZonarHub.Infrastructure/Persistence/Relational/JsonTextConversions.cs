using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// Stores JSON documents and identifier lists as portable text columns instead of engine-specific types
/// (<c>jsonb</c>, arrays). Each conversion pairs a converter with a comparer so change tracking compares
/// values, not references.
/// </summary>
internal static class JsonTextConversions
{
    internal static readonly ValueConverter<List<Guid>, string> GuidListConverter = new(
        value => SerializeGuids(value),
        text => DeserializeGuids(text));

    internal static readonly ValueComparer<List<Guid>> GuidListComparer = new(
        (left, right) => left!.SequenceEqual(right!),
        value => value.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)),
        value => value.ToList());

    internal static readonly ValueConverter<JsonElement, string> JsonElementConverter = new(
        value => value.GetRawText(),
        text => ParseElement(text));

    internal static readonly ValueComparer<JsonElement> JsonElementComparer = new(
        (left, right) => left.GetRawText() == right.GetRawText(),
        value => value.GetRawText().GetHashCode(StringComparison.Ordinal),
        value => value.Clone());

    /// <summary>Web (camelCase) names for the typed documents of <see cref="HasJsonDocumentConversion{T}"/>.</summary>
    private static readonly JsonSerializerOptions DocumentOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Maps a typed document (a plain class of the row) to its camelCase JSON text; compared by that text, snapshotted by a
    /// round trip. A null document is a null column.
    /// </summary>
    internal static PropertyBuilder<T?> HasJsonDocumentConversion<T>(this PropertyBuilder<T?> property)
        where T : class =>
        property.HasConversion(
            new ValueConverter<T?, string>(value => SerializeDocument(value), text => DeserializeDocument<T>(text)),
            new ValueComparer<T?>(
                (left, right) => SerializeDocument(left) == SerializeDocument(right),
                value => SerializeDocument(value).GetHashCode(StringComparison.Ordinal),
                value => DeserializeDocument<T>(SerializeDocument(value))));

    /// <summary>
    /// Maps a list of identifiers to a JSON array stored as text.
    /// </summary>
    internal static PropertyBuilder<List<Guid>> HasGuidListJsonConversion(this PropertyBuilder<List<Guid>> property) =>
        property.HasConversion(GuidListConverter, GuidListComparer);

    /// <summary>
    /// Maps a JSON document to its raw text.
    /// </summary>
    internal static PropertyBuilder<JsonElement> HasJsonTextConversion(this PropertyBuilder<JsonElement> property) =>
        property.HasConversion(JsonElementConverter, JsonElementComparer);

    private static string SerializeGuids(List<Guid> value) => JsonSerializer.Serialize(value);

    private static string SerializeDocument<T>(T? value)
        where T : class => JsonSerializer.Serialize(value, DocumentOptions);

    private static T? DeserializeDocument<T>(string text)
        where T : class => JsonSerializer.Deserialize<T>(text, DocumentOptions);

    private static List<Guid> DeserializeGuids(string text) => JsonSerializer.Deserialize<List<Guid>>(text) ?? [];

    private static JsonElement ParseElement(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
