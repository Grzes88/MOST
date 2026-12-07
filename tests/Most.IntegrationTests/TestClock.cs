namespace Most.IntegrationTests;

/// <summary>
/// The API's <see cref="TimeProvider"/> in tests: real time, which a test may move forward (e.g. past a scheduled
/// publication) and must move back when done. Tests of the collection run one at a time, so the shift is safe.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private long _offsetTicks;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddTicks(Interlocked.Read(ref _offsetTicks));

    /// <summary>Moves the clock forward until the returned handle is disposed.</summary>
    public IDisposable Advance(TimeSpan by)
    {
        Interlocked.Add(ref _offsetTicks, by.Ticks);
        return new Reset(this, by);
    }

    private sealed class Reset(TestClock clock, TimeSpan by) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                Interlocked.Add(ref clock._offsetTicks, -by.Ticks);
            }
        }
    }
}
