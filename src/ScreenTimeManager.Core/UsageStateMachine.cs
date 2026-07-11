namespace ScreenTimeManager.Core;

/// <summary>
/// 核心計時狀態機，對應 development-plan.md 4.1 節的狀態圖與 B1-B8 邊界規則。
/// 呼叫端需：
///  - 定期呼叫 <see cref="Tick"/>（例如每秒一次）以累計使用時間／倒數強制鎖定
///  - 在鎖定/登出/睡眠開始時呼叫 <see cref="NotifySessionInactive"/>
///  - 在解鎖/登入/喚醒時呼叫 <see cref="NotifySessionActive"/>
/// </summary>
public sealed class UsageStateMachine
{
    private readonly IClock _clock;
    private readonly ScreenTimeOptions _options;

    private DateTimeOffset _lastTick;
    private DateTimeOffset? _restStartedAt;

    public UsagePhase Phase { get; private set; } = UsagePhase.Using;
    public TimeSpan AccumulatedUsage { get; private set; } = TimeSpan.Zero;
    public TimeSpan ForcedLockRemaining { get; private set; } = TimeSpan.Zero;
    public bool IsSessionActive { get; private set; } = true;

    public event EventHandler? ReminderTriggered;
    public event EventHandler? ForcedLockTriggered;
    public event EventHandler? ForcedLockEnded;

    public UsageStateMachine(IClock clock, ScreenTimeOptions options)
    {
        _clock = clock;
        _options = options;
        _lastTick = clock.UtcNow;
    }

    /// <summary>依目前時鐘經過的時間推進狀態機。R1/R2/R4 的門檻判斷都在這裡發生。</summary>
    public void Tick()
    {
        var now = _clock.UtcNow;
        var delta = now - _lastTick;
        _lastTick = now;

        // B5：系統時鐘被往回調時，不倒扣已累計的時間，本次 tick 視為經過 0 秒。
        if (delta < TimeSpan.Zero)
        {
            delta = TimeSpan.Zero;
        }

        if (Phase == UsagePhase.ForcedLock)
        {
            AdvanceForcedLock(delta);
            return;
        }

        if (!IsSessionActive)
        {
            // R3：休息中（鎖定/登出/睡眠），時間不計入使用時間，等 NotifySessionActive 判定是否達標。
            return;
        }

        AccumulatedUsage += delta;

        if (Phase == UsagePhase.Using && AccumulatedUsage >= _options.ReminderThreshold)
        {
            Phase = UsagePhase.ReminderShown;
            ReminderTriggered?.Invoke(this, EventArgs.Empty);
        }

        if (AccumulatedUsage >= _options.ForcedLockThreshold)
        {
            EnterForcedLock();
        }
    }

    /// <summary>鎖定畫面／登出／進入睡眠時呼叫。</summary>
    public void NotifySessionInactive()
    {
        if (Phase == UsagePhase.ForcedLock || !IsSessionActive)
        {
            return;
        }

        IsSessionActive = false;
        _restStartedAt = _clock.UtcNow;
    }

    /// <summary>解鎖／登入／喚醒時呼叫。依休息時長判定 B1（未滿10分鐘延續）或 B2（滿10分鐘歸零）。</summary>
    public void NotifySessionActive()
    {
        if (IsSessionActive)
        {
            return;
        }

        var now = _clock.UtcNow;
        var restDuration = _restStartedAt.HasValue ? now - _restStartedAt.Value : TimeSpan.Zero;
        if (restDuration < TimeSpan.Zero)
        {
            restDuration = TimeSpan.Zero;
        }

        IsSessionActive = true;
        _restStartedAt = null;
        _lastTick = now;

        if (restDuration >= _options.RequiredRestDuration)
        {
            ResetUsage();
        }
    }

    /// <summary>強制鎖定期間輸入密碼提前解鎖。B7：成功則歸零並回到使用中。</summary>
    public bool TryUnlockWithPassword(string password, IPasswordVerifier verifier)
    {
        if (Phase != UsagePhase.ForcedLock)
        {
            return false;
        }

        if (!verifier.Verify(password))
        {
            return false;
        }

        CompleteForcedLock();
        return true;
    }

    /// <summary>開機時以持久化快照還原狀態，處理 B4（重開機規避防護）。</summary>
    public static UsageStateMachine RestoreFrom(IClock clock, ScreenTimeOptions options, PersistedState snapshot)
    {
        var machine = new UsageStateMachine(clock, options);
        var now = clock.UtcNow;

        var offline = now - snapshot.SavedAtUtc;
        // B5：若還原時發現存檔時間戳在「現在」之後（系統時間被回調過），
        // 一律視為離線 0 秒，不得因此被誤判為已完成休息而免費歸零。
        if (offline < TimeSpan.Zero)
        {
            offline = TimeSpan.Zero;
        }

        if (offline >= options.RequiredRestDuration)
        {
            machine.Phase = UsagePhase.Using;
            machine.AccumulatedUsage = TimeSpan.Zero;
            machine.ForcedLockRemaining = TimeSpan.Zero;
        }
        else if (snapshot.Phase == UsagePhase.ForcedLock)
        {
            var remaining = snapshot.ForcedLockRemaining - offline;
            if (remaining <= TimeSpan.Zero)
            {
                machine.Phase = UsagePhase.Using;
                machine.AccumulatedUsage = TimeSpan.Zero;
                machine.ForcedLockRemaining = TimeSpan.Zero;
            }
            else
            {
                machine.Phase = UsagePhase.ForcedLock;
                machine.ForcedLockRemaining = remaining;
                machine.AccumulatedUsage = snapshot.AccumulatedUsage;
            }
        }
        else
        {
            machine.AccumulatedUsage = snapshot.AccumulatedUsage;
            machine.Phase = snapshot.AccumulatedUsage >= options.ReminderThreshold
                ? UsagePhase.ReminderShown
                : UsagePhase.Using;
        }

        machine.IsSessionActive = true;
        machine._lastTick = now;
        return machine;
    }

    public PersistedState CreateSnapshot() => new()
    {
        Phase = Phase,
        AccumulatedUsage = AccumulatedUsage,
        ForcedLockRemaining = ForcedLockRemaining,
        SavedAtUtc = _clock.UtcNow,
    };

    private void AdvanceForcedLock(TimeSpan delta)
    {
        if (ForcedLockRemaining <= delta)
        {
            CompleteForcedLock();
        }
        else
        {
            ForcedLockRemaining -= delta;
        }
    }

    private void EnterForcedLock()
    {
        Phase = UsagePhase.ForcedLock;
        ForcedLockRemaining = _options.ForcedLockDuration;
        ForcedLockTriggered?.Invoke(this, EventArgs.Empty);
    }

    private void CompleteForcedLock()
    {
        ResetUsage();
        ForcedLockEnded?.Invoke(this, EventArgs.Empty);
    }

    private void ResetUsage()
    {
        AccumulatedUsage = TimeSpan.Zero;
        ForcedLockRemaining = TimeSpan.Zero;
        Phase = UsagePhase.Using;
    }
}
