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

    private static List<Guid> DeserializeGuids(string text) => JsonSerializer.Deserialize<List<Guid>>(text) ?? [];

    private static JsonElement ParseElement(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
