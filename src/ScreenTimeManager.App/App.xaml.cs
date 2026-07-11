using System.Windows;
using System.Windows.Threading;
using ScreenTimeManager.App.Services;
using ScreenTimeManager.App.Windows;
using ScreenTimeManager.Core;

namespace ScreenTimeManager.App;

/// <summary>
/// 組合根（composition root，development-plan.md M5）：
/// 建立計時引擎、還原持久化狀態、串接 Session 監聽、提醒視窗、強制鎖定覆蓋、系統匣圖示，
/// 並每秒 Tick 一次、每 30 秒與關鍵事件時儲存狀態快照。
/// </summary>
public partial class App : Application
{
    private readonly IStateRepository _stateRepository = new JsonFileStateRepository(AppPaths.StateFilePath);
    private readonly IConfigRepository _configRepository = new JsonFileConfigRepository(AppPaths.ConfigFilePath);
    private readonly IClock _clock = new SystemClock();

    private ScreenTimeOptions _options = null!;
    private UsageStateMachine _stateMachine = null!;
    private SessionMonitor _sessionMonitor = null!;
    private LockOverlayController _lockOverlayController = null!;
    private TrayIconService _trayIconService = null!;
    private DispatcherTimer _tickTimer = null!;
    private DispatcherTimer _saveTimer = null!;
    private ReminderWindow? _reminderWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var config = _configRepository.Load();
        _options = config.ToOptions();

        var snapshot = _stateRepository.Load();
        _stateMachine = snapshot is not null
            ? UsageStateMachine.RestoreFrom(_clock, _options, snapshot)
            : new UsageStateMachine(_clock, _options);

        _stateMachine.ReminderTriggered += (_, _) => Dispatcher.Invoke(ShowReminder);
        _stateMachine.ForcedLockTriggered += (_, _) => Dispatcher.Invoke(CloseReminderIfOpen);
        _stateMachine.ForcedLockEnded += (_, _) => SaveState();

        _sessionMonitor = new SessionMonitor(_stateMachine);
        _sessionMonitor.Start();

        _lockOverlayController = new LockOverlayController(_stateMachine, config.CreatePasswordVerifier());
        _trayIconService = new TrayIconService(_stateMachine);

        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += (_, _) => _stateMachine.Tick();
        _tickTimer.Start();

        // R1/B4：每 30 秒與應用程式關閉時存檔，開機時比對關機時長決定是否歸零。
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _saveTimer.Tick += (_, _) => SaveState();
        _saveTimer.Start();

        Microsoft.Win32.SystemEvents.SessionEnding += (_, _) => SaveState();
    }

    private void ShowReminder()
    {
        if (_reminderWindow is not null)
        {
            return;
        }

        _reminderWindow = new ReminderWindow(() => _options.ForcedLockThreshold - _stateMachine.AccumulatedUsage);
        _reminderWindow.Closed += (_, _) => _reminderWindow = null;
        _reminderWindow.Show();
    }

    private void CloseReminderIfOpen()
    {
        _reminderWindow?.Close();
    }

    private void SaveState()
    {
        _stateRepository.Save(_stateMachine.CreateSnapshot());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SaveState();
        _sessionMonitor.Dispose();
        _trayIconService.Dispose();
        base.OnExit(e);
    }
}
