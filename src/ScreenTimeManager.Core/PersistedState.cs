namespace ScreenTimeManager.Core;

/// <summary>寫入磁碟的計時快照，用於 B4：重開機不能規避計時。</summary>
public sealed class PersistedState
{
    public UsagePhase Phase { get; set; }
    public TimeSpan AccumulatedUsage { get; set; }
    public TimeSpan ForcedLockRemaining { get; set; }
    public DateTimeOffset SavedAtUtc { get; set; }
}
