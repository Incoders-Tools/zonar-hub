using ZonarHub.Application.Abstractions;
using ZonarHub.Application.Features.Complexes.SaveWithCourts;
using ZonarHub.Domain.Common;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// The <see cref="PersistenceConflictException"/> of a write the store refuses: a business refusal of the complex
/// aggregate, or a unique or foreign key violation reported with the error the caller chooses.
/// </summary>
internal static class StoreRefusals
{
    /// <summary>
    /// An aggregate the store refuses for a business rule (<see cref="ComplexAggregateErrors.Invalid"/>); nothing was
    /// written.
    /// </summary>
    internal static PersistenceConflictException Refused(string reason) =>
        new(ComplexAggregateErrors.Invalid, reason);

    /// <summary>
    /// The refusal with <paramref name="error"/> for a unique or foreign key violation, or null when the failure is
    /// another kind.
    /// </summary>
    internal static PersistenceConflictException? Conflict(
        IDatabaseErrorClassifier classifier,
        Exception exception,
        Error error)
    {
        var classified = classifier.Classify(exception);

        return classified.Kind is DatabaseErrorKind.UniqueViolation or DatabaseErrorKind.ForeignKeyViolation
            ? new PersistenceConflictException(error, classified.ConstraintName, exception)
            : null;
    }
}
