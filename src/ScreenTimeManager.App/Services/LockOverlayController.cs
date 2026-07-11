using System.Windows;
using ScreenTimeManager.App.Interop;
using ScreenTimeManager.App.Windows;
using ScreenTimeManager.Core;
using WinForms = System.Windows.Forms;

namespace ScreenTimeManager.App.Services;

/// <summary>
/// 強制鎖定的協調者（M4）：在所有螢幕上建立覆蓋視窗、啟動鍵盤 hook、
/// 處理密碼提前解鎖，並在 UsageStateMachine 觸發 ForcedLockEnded（滿10分鐘或密碼正確）時關閉覆蓋。
/// </summary>
public sealed class LockOverlayController
{
    private readonly UsageStateMachine _stateMachine;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly LowLevelKeyboardBlocker _keyboardBlocker = new();
    private readonly List<LockOverlayWindow> _windows = new();
    private bool _locked;

    public LockOverlayController(UsageStateMachine stateMachine, IPasswordVerifier passwordVerifier)
    {
        _stateMachine = stateMachine;
        _passwordVerifier = passwordVerifier;
        _stateMachine.ForcedLockTriggered += (_, _) => Application.Current.Dispatcher.Invoke(ShowLock);
        _stateMachine.ForcedLockEnded += (_, _) => Application.Current.Dispatcher.Invoke(HideLock);
    }

    private void ShowLock()
    {
        if (_locked)
        {
            return;
        }

        _locked = true;
        _keyboardBlocker.Start();

        var screens = WinForms.Screen.AllScreens;
        var primaryScreen = WinForms.Screen.PrimaryScreen ?? screens[0];

        foreach (var screen in screens)
        {
            var bounds = new Rect(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
            var isPrimary = screen.DeviceName == primaryScreen.DeviceName;
            var window = new LockOverlayWindow(bounds, isPrimary, () => _stateMachine.ForcedLockRemaining, TryUnlock);
            _windows.Add(window);
            window.Show();
        }
    }

    private bool TryUnlock(string password)
    {
        return _stateMachine.TryUnlockWithPassword(password, _passwordVerifier);
    }

    private void HideLock()
    {
        if (!_locked)
        {
            return;
        }

        _locked = false;
        _keyboardBlocker.Stop();

        foreach (var window in _windows)
        {
            window.Close();
        }

        _windows.Clear();
    }
}
