using ScreenTimeManager.Core;
using Xunit;

namespace ScreenTimeManager.Core.Tests;

public class UsageStateMachineTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static (UsageStateMachine machine, FakeClock clock) CreateMachine()
    {
        var clock = new FakeClock(Epoch);
        var machine = new UsageStateMachine(clock, ScreenTimeOptions.Default);
        return (machine, clock);
    }

    // UT-01：使用時間逐秒（本測試以分鐘為粒度）累加正確
    [Fact]
    public void Tick_AccumulatesUsageTime()
    {
        var (machine, clock) = CreateMachine();

        clock.Advance(TimeSpan.FromMinutes(5));
        machine.Tick();

        Assert.Equal(TimeSpan.FromMinutes(5), machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.Using, machine.Phase);
    }

    // UT-02：累計達 30 分鐘 → 觸發提醒事件，且只觸發一次
    [Fact]
    public void Tick_At30Minutes_TriggersReminderExactlyOnce()
    {
        var (machine, clock) = CreateMachine();
        var reminderCount = 0;
        machine.ReminderTriggered += (_, _) => reminderCount++;

        clock.Advance(TimeSpan.FromMinutes(30));
        machine.Tick();

        Assert.Equal(1, reminderCount);
        Assert.Equal(UsagePhase.ReminderShown, machine.Phase);

        clock.Advance(TimeSpan.FromMinutes(1));
        machine.Tick();

        Assert.Equal(1, reminderCount);
    }

    // UT-03：累計達 60 分鐘 → 觸發強制鎖定事件
    [Fact]
    public void Tick_At60Minutes_TriggersForcedLock()
    {
        var (machine, clock) = CreateMachine();
        var forcedLockCount = 0;
        machine.ForcedLockTriggered += (_, _) => forcedLockCount++;

        clock.Advance(TimeSpan.FromMinutes(60));
        machine.Tick();

        Assert.Equal(1, forcedLockCount);
        Assert.Equal(UsagePhase.ForcedLock, machine.Phase);
        Assert.Equal(TimeSpan.FromMinutes(10), machine.ForcedLockRemaining);
    }

    // UT-04：休息（鎖定）9 分 59 秒後回來 → 累計時間不歸零、從中斷點續計（B1）
    [Fact]
    public void Rest_UnderTenMinutes_DoesNotReset()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(35));
        machine.Tick();
        var usageBeforeRest = machine.AccumulatedUsage;

        machine.NotifySessionInactive();
        clock.Advance(TimeSpan.FromSeconds(9 * 60 + 59));
        machine.NotifySessionActive();
        machine.Tick();

        Assert.Equal(usageBeforeRest, machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.ReminderShown, machine.Phase);
    }

    // UT-05：休息（鎖定）10 分 0 秒後回來 → 累計時間歸零（B2/R3）
    [Fact]
    public void Rest_AtLeastTenMinutes_ResetsUsage()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(35));
        machine.Tick();

        machine.NotifySessionInactive();
        clock.Advance(TimeSpan.FromMinutes(10));
        machine.NotifySessionActive();

        Assert.Equal(TimeSpan.Zero, machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.Using, machine.Phase);
    }

    // UT-06：鎖定期間的時間不計入使用時間
    [Fact]
    public void InactiveSession_DoesNotAccumulateUsage()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(5));
        machine.Tick();
        var usageBeforeLock = machine.AccumulatedUsage;

        machine.NotifySessionInactive();
        clock.Advance(TimeSpan.FromMinutes(5));
        machine.Tick(); // 鎖定中呼叫 Tick 不應累加使用時間

        Assert.Equal(usageBeforeLock, machine.AccumulatedUsage);

        clock.Advance(TimeSpan.FromMinutes(2)); // 總休息 7 分，未滿 10 分
        machine.NotifySessionActive();

        Assert.Equal(usageBeforeLock, machine.AccumulatedUsage);
    }

    // UT-07：閒置（無鎖定事件）30 分鐘 → 照常累計並觸發提醒（R3：閒置不算休息）
    [Fact]
    public void IdleWithoutLocking_StillAccumulatesAndTriggersReminder()
    {
        var (machine, clock) = CreateMachine();
        var reminderCount = 0;
        machine.ReminderTriggered += (_, _) => reminderCount++;

        // 完全沒有呼叫 NotifySessionInactive，模擬孩子放著不動但畫面沒鎖定
        clock.Advance(TimeSpan.FromMinutes(30));
        machine.Tick();

        Assert.Equal(1, reminderCount);
        Assert.Equal(TimeSpan.FromMinutes(30), machine.AccumulatedUsage);
    }

    // UT-08：強制鎖定滿 10 分鐘 → 自動解除且累計歸零（B6）
    [Fact]
    public void ForcedLock_AutoEndsAfterDuration_AndResetsUsage()
    {
        var (machine, clock) = CreateMachine();
        var endedCount = 0;
        machine.ForcedLockEnded += (_, _) => endedCount++;

        clock.Advance(TimeSpan.FromMinutes(60));
        machine.Tick();
        Assert.Equal(UsagePhase.ForcedLock, machine.Phase);

        clock.Advance(TimeSpan.FromMinutes(10));
        machine.Tick();

        Assert.Equal(1, endedCount);
        Assert.Equal(UsagePhase.Using, machine.Phase);
        Assert.Equal(TimeSpan.Zero, machine.AccumulatedUsage);
        Assert.Equal(TimeSpan.Zero, machine.ForcedLockRemaining);
    }

    // UT-11：強制鎖定期間輸入正確密碼提前解鎖 → 歸零並回到使用中（B7）
    [Fact]
    public void TryUnlockWithPassword_CorrectPassword_EndsForcedLockAndResetsUsage()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(60));
        machine.Tick();
        Assert.Equal(UsagePhase.ForcedLock, machine.Phase);

        var salt = PasswordVerifier.GenerateSalt();
        var hash = PasswordVerifier.ComputeHash("Pin67074", salt);
        var verifier = new PasswordVerifier(hash, salt);

        var unlocked = machine.TryUnlockWithPassword("Pin67074", verifier);

        Assert.True(unlocked);
        Assert.Equal(UsagePhase.Using, machine.Phase);
        Assert.Equal(TimeSpan.Zero, machine.AccumulatedUsage);
    }

    [Fact]
    public void TryUnlockWithPassword_WrongPassword_StaysLocked()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(60));
        machine.Tick();

        var salt = PasswordVerifier.GenerateSalt();
        var hash = PasswordVerifier.ComputeHash("Pin67074", salt);
        var verifier = new PasswordVerifier(hash, salt);

        var unlocked = machine.TryUnlockWithPassword("wrong", verifier);

        Assert.False(unlocked);
        Assert.Equal(UsagePhase.ForcedLock, machine.Phase);
    }

    // UT-13a：開機還原時，離線（關機）期間 <10 分鐘 → 延續累計（B4）
    [Fact]
    public void RestoreFrom_OfflineUnderTenMinutes_ContinuesAccumulatedUsage()
    {
        var savedAt = Epoch;
        var snapshot = new PersistedState
        {
            Phase = UsagePhase.ReminderShown,
            AccumulatedUsage = TimeSpan.FromMinutes(50),
            ForcedLockRemaining = TimeSpan.Zero,
            SavedAtUtc = savedAt,
        };

        var clock = new FakeClock(savedAt + TimeSpan.FromMinutes(5)); // 關機 5 分鐘後重開機
        var machine = UsageStateMachine.RestoreFrom(clock, ScreenTimeOptions.Default, snapshot);

        Assert.Equal(TimeSpan.FromMinutes(50), machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.ReminderShown, machine.Phase);
    }

    // UT-13b：開機還原時，離線期間 >=10 分鐘 → 歸零（B4）
    [Fact]
    public void RestoreFrom_OfflineAtLeastTenMinutes_ResetsUsage()
    {
        var savedAt = Epoch;
        var snapshot = new PersistedState
        {
            Phase = UsagePhase.ReminderShown,
            AccumulatedUsage = TimeSpan.FromMinutes(50),
            ForcedLockRemaining = TimeSpan.Zero,
            SavedAtUtc = savedAt,
        };

        var clock = new FakeClock(savedAt + TimeSpan.FromMinutes(15)); // 關機 15 分鐘後重開機
        var machine = UsageStateMachine.RestoreFrom(clock, ScreenTimeOptions.Default, snapshot);

        Assert.Equal(TimeSpan.Zero, machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.Using, machine.Phase);
    }

    // UT-14：系統時鐘往回調 → 累計時間不減少（B5）
    [Fact]
    public void Tick_SystemClockMovedBackward_DoesNotDecreaseUsage()
    {
        var (machine, clock) = CreateMachine();
        clock.Advance(TimeSpan.FromMinutes(20));
        machine.Tick();
        var usageBeforeRollback = machine.AccumulatedUsage;

        clock.SetTo(clock.UtcNow - TimeSpan.FromMinutes(10)); // 時鐘被往回調
        machine.Tick();

        Assert.True(machine.AccumulatedUsage >= usageBeforeRollback);
    }

    // UT-15：持久化時間戳出現在未來（代表系統時間曾被回調）→ 合理性檢查，不得因此免費歸零（B5）
    [Fact]
    public void RestoreFrom_SavedTimestampInFuture_DoesNotGrantFreeReset()
    {
        var now = Epoch;
        var snapshot = new PersistedState
        {
            Phase = UsagePhase.ReminderShown,
            AccumulatedUsage = TimeSpan.FromMinutes(40),
            ForcedLockRemaining = TimeSpan.Zero,
            SavedAtUtc = now + TimeSpan.FromHours(1), // 存檔時間戳晚於「現在」
        };

        var clock = new FakeClock(now);
        var machine = UsageStateMachine.RestoreFrom(clock, ScreenTimeOptions.Default, snapshot);

        Assert.Equal(TimeSpan.FromMinutes(40), machine.AccumulatedUsage);
        Assert.Equal(UsagePhase.ReminderShown, machine.Phase);
    }
}
