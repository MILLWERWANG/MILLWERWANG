namespace ScreenTimeManager.App.Interop;

/// <summary>
/// 全域低階鍵盤 hook，強制鎖定期間攔截 Win 鍵、Alt+Tab、Alt+F4、Ctrl+Esc，
/// 使孩子無法切走或關閉鎖定覆蓋視窗。
///
/// 已知限制（development-plan.md 第 6 節）：Ctrl+Alt+Del 屬於 Windows 安全性注意序列
/// （Secure Attention Sequence），依系統設計無法被任何應用程式攔截；只能在偵測到
/// 使用者由安全桌面返回後，立即重新取得前景並覆蓋畫面（見 LockOverlayController）。
/// </summary>
public sealed class LowLevelKeyboardBlocker : IDisposable
{
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private nint _hookHandle;
    private bool _active;

    public LowLevelKeyboardBlocker()
    {
        // 必須保存委派的強參考，避免被 GC 回收後 hook callback 變成無效指標。
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookHandle != 0)
        {
            return;
        }

        var moduleHandle = NativeMethods.GetModuleHandle(null);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, moduleHandle, 0);
        _active = true;
    }

    public void Stop()
    {
        _active = false;
        if (_hookHandle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (_active && nCode >= 0 && ShouldBlock(wParam, lParam))
        {
            return 1; // 吃掉此按鍵，不交給系統／其他視窗處理
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static bool ShouldBlock(nint wParam, nint lParam)
    {
        if (wParam != NativeMethods.WM_KEYDOWN && wParam != NativeMethods.WM_SYSKEYDOWN)
        {
            return false;
        }

        var info = System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        var vkCode = info.vkCode;

        if (vkCode == NativeMethods.VK_LWIN || vkCode == NativeMethods.VK_RWIN)
        {
            return true; // Win 鍵
        }

        var altDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
        if (altDown && (vkCode == NativeMethods.VK_TAB || vkCode == NativeMethods.VK_F4))
        {
            return true; // Alt+Tab、Alt+F4
        }

        var ctrlDown = (NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0; // VK_CONTROL
        if (ctrlDown && vkCode == NativeMethods.VK_ESCAPE)
        {
            return true; // Ctrl+Esc（開始功能表）
        }

        return false;
    }

    public void Dispose() => Stop();
}
