using ScreenTimeManager.Core;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ScreenTimeManager.App.Services;

/// <summary>
/// 系統匣圖示，顯示目前累計使用時間；不提供「結束」選單項目，
/// 避免孩子直接從系統匣結束程式（即使結束，watchdog 排程也會在 1 分鐘內重啟）。
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly UsageStateMachine _stateMachine;

    public TrayIconService(UsageStateMachine stateMachine)
    {
        _stateMachine = stateMachine;

        var contextMenu = new WinForms.ContextMenuStrip();
        contextMenu.Items.Add("使用時間管理工具", null, (_, _) => { }).Enabled = false;

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = Drawing.SystemIcons.Application,
            Visible = true,
            Text = "使用時間管理工具",
            ContextMenuStrip = contextMenu,
        };

        _notifyIcon.DoubleClick += (_, _) => ShowStatusBalloon();
    }

    private void ShowStatusBalloon()
    {
        var text = _stateMachine.Phase switch
        {
            UsagePhase.ForcedLock => $"強制鎖定中，剩餘 {_stateMachine.ForcedLockRemaining:mm\\:ss}",
            _ => $"已連續使用 {_stateMachine.AccumulatedUsage:mm\\:ss}",
        };

        _notifyIcon.BalloonTipTitle = "使用時間管理工具";
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(3000);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
