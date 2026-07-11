namespace ScreenTimeManager.Core;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
