namespace ScreenTimeManager.Core;

/// <summary>對應 development-plan.md 的 R2/R3/R4：提醒門檻、強制鎖定門檻、必要休息時間、強制鎖定時長。</summary>
public sealed class ScreenTimeOptions
{
    public required TimeSpan ReminderThreshold { get; init; }
    public required TimeSpan ForcedLockThreshold { get; init; }
    public required TimeSpan RequiredRestDuration { get; init; }
    public required TimeSpan ForcedLockDuration { get; init; }

    public static ScreenTimeOptions Default { get; } = new()
    {
        ReminderThreshold = TimeSpan.FromMinutes(30),
        ForcedLockThreshold = TimeSpan.FromMinutes(60),
        RequiredRestDuration = TimeSpan.FromMinutes(10),
        ForcedLockDuration = TimeSpan.FromMinutes(10),
    };

    /// <summary>test-plan.md 2.2 節「縮時測試模式」：分鐘等比縮為秒。</summary>
    public static ScreenTimeOptions DebugFast { get; } = new()
    {
        ReminderThreshold = TimeSpan.FromSeconds(30),
        ForcedLockThreshold = TimeSpan.FromSeconds(60),
        RequiredRestDuration = TimeSpan.FromSeconds(10),
        ForcedLockDuration = TimeSpan.FromSeconds(10),
    };
}
