using ScreenTimeManager.Core;

namespace ScreenTimeManager.Core.Tests;

public sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; }

    public FakeClock(DateTimeOffset start)
    {
        UtcNow = start;
    }

    public void Advance(TimeSpan delta) => UtcNow += delta;

    public void SetTo(DateTimeOffset value) => UtcNow = value;
}
