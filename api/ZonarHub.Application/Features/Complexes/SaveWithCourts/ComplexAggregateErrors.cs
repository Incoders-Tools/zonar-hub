using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.Complexes.SaveWithCourts;

/// <summary>
/// Errors of saving a complex with its courts. The store raises <see cref="Invalid"/> and <see cref="Conflict"/>
/// through <see cref="Abstractions.PersistenceConflictException"/> when it refuses the aggregate.
/// </summary>
public static class ComplexAggregateErrors
{
    /// <summary>The aggregate is malformed or refers to rows that do not fit (another organization or complex).</summary>
    public static readonly Error Invalid = Error.Validation("complexes.aggregate_invalid", "complexes.errors.aggregate_invalid");

    /// <summary>The caller may not save complexes of the organization.</summary>
    public static readonly Error Forbidden = Error.Failure("complexes.aggregate_forbidden", "complexes.errors.aggregate_forbidden");

    /// <summary>A unique or foreign key rule refused the aggregate (a taken key, an unknown sport).</summary>
    public static readonly Error Conflict = Error.Conflict("complexes.aggregate_conflict", "complexes.errors.aggregate_conflict");
}
