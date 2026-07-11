using Microsoft.Win32;
using ScreenTimeManager.Core;

namespace ScreenTimeManager.App.Services;

/// <summary>
/// 監聽 Windows Session 事件（鎖定/解鎖/登出/睡眠喚醒），
/// 轉譯為 UsageStateMachine.NotifySessionInactive/Active 呼叫。
/// 對應 development-plan.md M2、B3（睡眠視同鎖定）。
/// </summary>
public sealed class SessionMonitor : IDisposable
{
    private readonly UsageStateMachine _stateMachine;
    private bool _disposed;

    public SessionMonitor(UsageStateMachine stateMachine)
    {
        _stateMachine = stateMachine;
    }

    public void Start()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.SessionEnding += OnSessionEnding;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            // 鎖定畫面、切換使用者、登出、遠端桌面斷線 → 視為休息開始
            case SessionSwitchReason.SessionLock:
            case SessionSwitchReason.SessionLogoff:
            case SessionSwitchReason.ConsoleDisconnect:
            case SessionSwitchReason.RemoteDisconnect:
                _stateMachine.NotifySessionInactive();
                break;

            // 解鎖、登入、遠端桌面重新連線 → 視為休息結束
            case SessionSwitchReason.SessionUnlock:
            case SessionSwitchReason.SessionLogon:
            case SessionSwitchReason.ConsoleConnect:
            case SessionSwitchReason.RemoteConnect:
                _stateMachine.NotifySessionActive();
                break;
        }
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        _stateMachine.NotifySessionInactive();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        // B3：睡眠／休眠視同鎖定
        switch (e.Mode)
        {
            case PowerModes.Suspend:
                _stateMachine.NotifySessionInactive();
                break;
            case PowerModes.Resume:
                _stateMachine.NotifySessionActive();
                break;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.SessionEnding -= OnSessionEnding;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _disposed = true;
    }
}
