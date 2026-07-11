namespace ScreenTimeManager.Core;

/// <summary>
/// 狀態檔／設定檔存放路徑。使用 %ProgramData%（機器層級、非使用者個人資料夾）。
/// 依 deploy/install.ps1 設定的 ACL：config.json（密碼雜湊、時間參數）僅系統管理員可寫，
/// 孩子帳戶（標準使用者）唯讀；state.json 因需由孩子帳戶互動階段中執行的程式本身持續寫入
/// （每 30 秒存檔一次），故孩子帳戶對該檔案有寫入權限——這是 development-plan.md 6 節
/// 已知限制之一：技術上熟悉的孩子仍可能直接編輯 state.json 竄改累計時間，
/// 徹底解決需將計時判斷邏輯移至 SYSTEM 層級的 Windows 服務（列為未來加強項目）。
/// </summary>
public static class AppPaths
{
    private const string AppFolderName = "ScreenTimeManager";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppFolderName);

    public static string StateFilePath => Path.Combine(DataDirectory, "state.json");

    public static string ConfigFilePath => Path.Combine(DataDirectory, "config.json");
}
