using Npgsql;

namespace ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

/// <summary>
/// Maps PostgreSQL SQLSTATE codes: <c>23505</c> unique, <c>23503</c> foreign key, <c>40001</c> serialization.
/// </summary>
internal sealed class NpgsqlDatabaseErrorClassifier : IDatabaseErrorClassifier
{
    public DatabaseError Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState switch
                {
                    PostgresErrorCodes.UniqueViolation => new(DatabaseErrorKind.UniqueViolation, postgres.ConstraintName),
                    PostgresErrorCodes.ForeignKeyViolation => new(DatabaseErrorKind.ForeignKeyViolation, postgres.ConstraintName),
                    PostgresErrorCodes.SerializationFailure => new(DatabaseErrorKind.SerializationFailure, postgres.ConstraintName),
                    _ => DatabaseError.Unknown,
                };
            }
        }

        return DatabaseError.Unknown;
    }
}
