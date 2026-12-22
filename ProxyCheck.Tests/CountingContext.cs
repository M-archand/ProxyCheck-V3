namespace ProxyCheck.Tests;

/// <summary>
/// Counts the callbacks that an await posts to it. It runs them on the thread pool, so that a missing
/// ConfigureAwait(false) fails an assertion instead of blocking the test run
/// </summary>
public sealed class CountingContext : SynchronizationContext
{
    private int _posts;

    public int Posts => Volatile.Read(ref _posts);

    public override void Post(SendOrPostCallback d, object? state)
    {
        Interlocked.Increment(ref _posts);
        ThreadPool.QueueUserWorkItem(_ => d(state));
    }
}
