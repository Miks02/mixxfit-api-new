using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MixxFit.IntegrationTests.Common;

/// <summary>
/// Holds back <c>SaveChangesAsync</c> calls that add a given entity until the expected number of them arrive, then
/// releases them together. Both requests of a race have then read the same state before either writes, so the race
/// is deterministic. Disarmed by default and by <see cref="IntegrationTestFactory.ResetDatabaseAsync"/>.
/// </summary>
public sealed class SaveChangesBarrier : SaveChangesInterceptor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private Gate? _gate;

    public void ArmFor<TEntity>(int participants) where TEntity : class
    {
        lock (_lock)
            _gate = new Gate(participants, context => context.ChangeTracker.Entries<TEntity>()
                .Any(e => e.State == EntityState.Added));
    }

    public void Reset()
    {
        lock (_lock)
            _gate = null;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Gate? gate;
        lock (_lock)
            gate = _gate;

        if (gate is not null && eventData.Context is { } context && gate.Matches(context))
            await gate.ArriveAsync(cancellationToken);

        return result;
    }

    private sealed class Gate(int participants, Func<DbContext, bool> matches)
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        public bool Matches(DbContext context) => matches(context);

        public async Task ArriveAsync(CancellationToken ct)
        {
            var arrived = Interlocked.Increment(ref _arrived);
            if (arrived > participants)
                return;

            if (arrived == participants)
                _released.TrySetResult();

            try
            {
                await _released.Task.WaitAsync(Timeout, ct);
            }
            catch (TimeoutException)
            {
                throw new TimeoutException(
                    $"Only {Volatile.Read(ref _arrived)} of {participants} saves reached the barrier within {Timeout}.");
            }
        }
    }
}
