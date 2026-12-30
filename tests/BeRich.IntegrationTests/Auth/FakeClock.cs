namespace BeRich.IntegrationTests.Auth;

/// <summary>A clock the test moves forward, so session limits of minutes and hours run instantly.</summary>
public sealed class FakeClock : TimeProvider
{
    private readonly Lock _lock = new();
    private DateTimeOffset _now = System.GetUtcNow();

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now;
        }
    }

    public void Advance(TimeSpan duration)
    {
        lock (_lock)
        {
            _now += duration;
        }
    }
}
