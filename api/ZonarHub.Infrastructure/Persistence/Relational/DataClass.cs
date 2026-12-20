using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// What a table holds, so a move to another database, engine or host knows which rows to preserve.
/// The catalog of tables and classes is documented in <c>docs/persistence/data-dictionary.md</c>.
/// </summary>
public enum DataClass
{
    /// <summary>Fixed catalog rows seeded by the model; they move with the system.</summary>
    System,

    /// <summary>Settings edited at run time; preserve them on migration.</summary>
    Configuration,

    /// <summary>Data created by tenants and their users.</summary>
    Tenant,

    /// <summary>Append-only or security audit records.</summary>
    Audit,
}

/// <summary>
/// Reads and writes the <see cref="AnnotationName"/> annotation on entity types.
/// </summary>
public static class DataClassAnnotations
{
    /// <summary>
    /// The model annotation that carries the <see cref="DataClass"/> of an entity type.
    /// </summary>
    public const string AnnotationName = "ZonarHub:DataClass";

    /// <summary>
    /// Marks the entity type with its data class.
    /// </summary>
    public static EntityTypeBuilder<TEntity> HasDataClass<TEntity>(this EntityTypeBuilder<TEntity> builder, DataClass dataClass)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.HasAnnotation(AnnotationName, dataClass.ToString());
    }

    /// <summary>
    /// Returns the data class of the entity type, or <see langword="null"/> when it has none.
    /// </summary>
    public static DataClass? FindDataClass(this IReadOnlyEntityType entityType)
    {
        ArgumentNullException.ThrowIfNull(entityType);

        return entityType.FindAnnotation(AnnotationName)?.Value is string value
            && Enum.TryParse<DataClass>(value, out var dataClass)
                ? dataClass
                : null;
    }
}
