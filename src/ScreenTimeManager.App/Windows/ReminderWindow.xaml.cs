using System.Windows;
using System.Windows.Threading;

namespace ScreenTimeManager.App.Windows;

/// <summary>
/// 30 分鐘提醒視窗（R2）。顯示距離 60 分鐘強制鎖定的剩餘時間，
/// 每秒更新一次；使用時間歸零（完成休息）或視窗被關閉時由呼叫端自行處理。
/// </summary>
public partial class ReminderWindow : Window
{
    private readonly DispatcherTimer _timer;
    private readonly Func<TimeSpan> _timeUntilForcedLock;

    public ReminderWindow(Func<TimeSpan> timeUntilForcedLock)
    {
        InitializeComponent();
        _timeUntilForcedLock = timeUntilForcedLock;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateCountdown();
        UpdateCountdown();
        _timer.Start();

        Closed += (_, _) => _timer.Stop();
    }

    private void UpdateCountdown()
    {
        var remaining = _timeUntilForcedLock();
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        CountdownText.Text = $"若不休息，還有 {remaining:mm\\:ss} 將被強制鎖定畫面";
    }
}
