namespace ZonarHub.Infrastructure.Persistence.Relational;

/// <summary>
/// Engine-independent kind of a database failure.
/// </summary>
public enum DatabaseErrorKind
{
    /// <summary>The failure is not one the API maps.</summary>
    Unknown,

    /// <summary>A unique index or constraint rejected the change.</summary>
    UniqueViolation,

    /// <summary>A foreign key rejected the change.</summary>
    ForeignKeyViolation,

    /// <summary>The transaction could not be serialized; retrying it may succeed.</summary>
    SerializationFailure,
}

/// <summary>
/// A classified database failure.
/// </summary>
/// <param name="Kind">The engine-independent kind.</param>
/// <param name="ConstraintName">The violated constraint or index, when the engine reports it.</param>
public sealed record DatabaseError(DatabaseErrorKind Kind, string? ConstraintName)
{
    /// <summary>
    /// A failure the API does not map.
    /// </summary>
    public static DatabaseError Unknown { get; } = new(DatabaseErrorKind.Unknown, null);
}

/// <summary>
/// Translates a provider exception into a <see cref="DatabaseError"/>, so repositories map conflicts by
/// kind and constraint name without knowing the engine's error codes.
/// </summary>
public interface IDatabaseErrorClassifier
{
    /// <summary>
    /// Classifies the exception, searching its inner exceptions for the provider error.
    /// </summary>
    DatabaseError Classify(Exception exception);
}
