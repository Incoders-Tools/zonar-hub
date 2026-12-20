using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ZonarHub.Tests.Infrastructure.Persistence.Relational.Repositories.Registrations;

/// <summary>
/// Runs <paramref name="before"/> ahead of every command whose text contains each of <paramref name="fragments"/>
/// (ordinal: SQL keywords are uppercase, names lowercase), so a test can interleave two writers or inject a failure at
/// an exact statement.
/// </summary>
internal sealed class BeforeCommandInterceptor(Func<Task> before, params string[] fragments) : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    private Task RunAsync(DbCommand command) =>
        fragments.All(f => command.CommandText.Contains(f, StringComparison.Ordinal)) ? before() : Task.CompletedTask;
}

/// <summary>Holds every party until all <paramref name="parties"/> have arrived (each party arrives once).</summary>
internal sealed class Rendezvous(int parties)
{
    private readonly TaskCompletionSource _allArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waiting = parties;

    /// <summary>A step for <see cref="BeforeCommandInterceptor"/> that waits only the first time it runs.</summary>
    public Func<Task> OnceForEachParty()
    {
        var arrived = false;
        return () =>
        {
            if (arrived)
                return Task.CompletedTask;

            arrived = true;
            if (Interlocked.Decrement(ref _waiting) == 0)
                _allArrived.SetResult();
            return _allArrived.Task.WaitAsync(TimeSpan.FromSeconds(30));
        };
    }
}
