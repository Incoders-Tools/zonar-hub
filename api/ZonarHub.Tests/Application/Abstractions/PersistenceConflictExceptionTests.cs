using ZonarHub.Application.Abstractions;
using ZonarHub.Domain.Players;

namespace ZonarHub.Tests.Application.Abstractions;

public sealed class PersistenceConflictExceptionTests
{
    [Fact]
    public void WithoutDetail_TheMessageNamesTheErrorCodeOnly()
    {
        var refused = new PersistenceConflictException(PlayerErrors.EmailTaken);

        Assert.Same(PlayerErrors.EmailTaken, refused.Error);
        Assert.Equal("The store refused the write: players.email_taken.", refused.Message);
        Assert.Null(refused.InnerException);
    }

    [Fact]
    public void WithDetailAndCause_TheMessageAddsTheDetail_AndKeepsTheCause()
    {
        var cause = new InvalidOperationException("unique violation");

        var refused = new PersistenceConflictException(PersistenceErrors.Conflict, "ux_tournaments_org_key", cause);

        Assert.Equal(PersistenceErrors.Conflict, refused.Error);
        Assert.Equal("The store refused the write: persistence.conflict (ux_tournaments_org_key).", refused.Message);
        Assert.Same(cause, refused.InnerException);
    }

    [Fact]
    public void PersistenceConflict_IsAConflictError()
    {
        Assert.Equal(
            ("persistence.conflict", "persistence.errors.conflict", ZonarHub.Domain.Common.ErrorType.Conflict),
            (PersistenceErrors.Conflict.Code, PersistenceErrors.Conflict.MessageKey, PersistenceErrors.Conflict.Type));
    }
}
