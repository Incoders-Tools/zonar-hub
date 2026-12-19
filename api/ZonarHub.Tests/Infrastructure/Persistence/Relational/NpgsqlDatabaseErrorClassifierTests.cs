using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZonarHub.Infrastructure.Persistence.Relational;
using ZonarHub.Infrastructure.Persistence.Relational.PostgreSql;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational;

[Collection(PostgreSqlCollection.Name)]
public sealed class NpgsqlDatabaseErrorClassifierTests(PostgreSqlFixture fixture)
{
    private readonly NpgsqlDatabaseErrorClassifier _classifier = new();

    [Fact]
    public async Task DuplicateUniqueKey_IsAUniqueViolation_NamingTheIndex()
    {
        var connectionString = await fixture.DatabaseForAsync(GetType());
        await using (var setup = PostgreSqlFixture.CreateContext(connectionString))
        {
            setup.Tenants.Add(TestRows.Tenant("duplicate-key"));
            await setup.SaveChangesAsync();
        }

        await using var context = PostgreSqlFixture.CreateContext(connectionString);
        var duplicate = TestRows.Tenant("duplicate-key");
        duplicate.ContactEmail = "other@example.test";
        context.Tenants.Add(duplicate);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());

        Assert.Equal(new DatabaseError(DatabaseErrorKind.UniqueViolation, "ux_tenants_key"), _classifier.Classify(exception));
    }

    [Fact]
    public async Task MissingParent_IsAForeignKeyViolation_NamingTheConstraint()
    {
        await using var context = PostgreSqlFixture.CreateContext(await fixture.DatabaseForAsync(GetType()));
        context.Courts.Add(TestRows.Court(complexId: Guid.NewGuid()));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());

        Assert.Equal(new DatabaseError(DatabaseErrorKind.ForeignKeyViolation, "fk_courts_complex"), _classifier.Classify(exception));
    }

    [Fact]
    public void SerializationFailure_IsClassified_WhereverItIsNested()
    {
        var postgres = new PostgresException("could not serialize access", "ERROR", "ERROR", PostgresErrorCodes.SerializationFailure);
        var nested = new DbUpdateException("save failed", new InvalidOperationException("wrapper", postgres));

        Assert.Equal(new DatabaseError(DatabaseErrorKind.SerializationFailure, null), _classifier.Classify(nested));
    }

    [Fact]
    public void OtherPostgresErrors_AndNonDatabaseErrors_AreUnknown()
    {
        var notNull = new PostgresException("null value", "ERROR", "ERROR", PostgresErrorCodes.NotNullViolation);

        Assert.Same(DatabaseError.Unknown, _classifier.Classify(new DbUpdateException("save failed", notNull)));
        Assert.Same(DatabaseError.Unknown, _classifier.Classify(new TimeoutException("slow")));
        Assert.Equal(new DatabaseError(DatabaseErrorKind.Unknown, null), DatabaseError.Unknown);
    }
}
