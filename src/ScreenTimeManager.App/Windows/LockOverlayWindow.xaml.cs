using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ScreenTimeManager.App.Windows;

/// <summary>
/// 全螢幕強制鎖定覆蓋視窗（R4）。每個螢幕各建立一個實例（LockOverlayController 負責），
/// 只有主螢幕的實例顯示密碼輸入框與倒數文字，其餘螢幕僅顯示純黑覆蓋避免孩子把視窗拖到別的螢幕操作。
/// </summary>
public partial class LockOverlayWindow : Window
{
    private readonly bool _isPrimary;
    private readonly Func<TimeSpan> _remainingLockTime;
    private readonly Func<string, bool> _tryUnlock;
    private readonly DispatcherTimer _timer;

    public LockOverlayWindow(Rect screenBounds, bool isPrimary, Func<TimeSpan> remainingLockTime, Func<string, bool> tryUnlock)
    {
        InitializeComponent();

        _isPrimary = isPrimary;
        _remainingLockTime = remainingLockTime;
        _tryUnlock = tryUnlock;

        Left = screenBounds.Left;
        Top = screenBounds.Top;
        Width = screenBounds.Width;
        Height = screenBounds.Height;

        PrimaryContent.Visibility = isPrimary ? Visibility.Visible : Visibility.Collapsed;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateCountdown();

        Loaded += OnLoaded;
        Closed += (_, _) => _timer.Stop();

        // 失去焦點時（例如孩子按了 Ctrl+Alt+Del 進入安全桌面後又返回）立即搶回前景，
        // 這是應用層能做到的最大程度緩解，Ctrl+Alt+Del 本身無法被攔截（見 development-plan.md 已知限制）。
        Deactivated += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, ReassertForeground);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateCountdown();
        _timer.Start();
        ReassertForeground();

        if (_isPrimary)
        {
            PasswordInput.Focus();
        }
    }

    private void ReassertForeground()
    {
        if (!IsVisible)
        {
            return;
        }

        Topmost = false;
        Topmost = true;
        Activate();
        if (_isPrimary)
        {
            PasswordInput.Focus();
        }
    }

    private void UpdateCountdown()
    {
        var remaining = _remainingLockTime();
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        CountdownText.Text = remaining.ToString(@"mm\:ss");
    }

    private void PasswordInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AttemptUnlock();
        }
    }

    private void UnlockButton_Click(object sender, RoutedEventArgs e)
    {
        AttemptUnlock();
    }

    private void AttemptUnlock()
    {
        var password = PasswordInput.Password;
        if (_tryUnlock(password))
        {
            ErrorText.Visibility = Visibility.Collapsed;
            return; // 呼叫端（LockOverlayController）會在密碼正確後關閉所有覆蓋視窗
        }

        ErrorText.Text = "密碼錯誤，請再試一次";
        ErrorText.Visibility = Visibility.Visible;
        PasswordInput.Clear();
        PasswordInput.Focus();
    }
}
