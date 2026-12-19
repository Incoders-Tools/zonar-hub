using System.Net;

namespace ZonarHub.Infrastructure.Persistence.Relational.Repositories.VenueAndTournament;

/// <summary>
/// Raises the failures the PostgREST adapter raised, so the use cases keep mapping them unchanged: a business
/// refusal of the former stored function answered <c>400</c>, and a unique or foreign key violation answered
/// <c>409</c>. Both surface as <see cref="HttpRequestException"/> with that status code.
/// </summary>
internal static class StoreRefusals
{
    /// <summary>A write the store refuses for a business rule; nothing was written.</summary>
    internal static HttpRequestException Refused(string reason) =>
        new(reason, inner: null, HttpStatusCode.BadRequest);

    /// <summary>
    /// The <c>409</c> failure for a unique or foreign key violation, or null when the failure is another kind.
    /// </summary>
    internal static HttpRequestException? Conflict(IDatabaseErrorClassifier classifier, Exception exception)
    {
        var error = classifier.Classify(exception);

        return error.Kind is DatabaseErrorKind.UniqueViolation or DatabaseErrorKind.ForeignKeyViolation
            ? new HttpRequestException(
                $"The store refused the write ({error.ConstraintName}).", exception, HttpStatusCode.Conflict)
            : null;
    }
}
