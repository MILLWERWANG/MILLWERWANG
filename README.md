# Windows 兒童螢幕使用時間管理工具

為家中兒童使用的 Windows PC 設計的使用時間管理工具，強制執行「用 30 分鐘、休息 10 分鐘」的作息：

- 開機／登入後自動開始計算連續使用時間
- 連續使用滿 **30 分鐘** → 跳出提醒視窗，要求休息 10 分鐘
- 休息必須是**關機、登出或鎖定 PC** 達 10 分鐘以上才算數；單純閒置不算休息
- 連續使用滿 **60 分鐘**未休息 → **強制鎖定畫面 10 分鐘**
- 強制鎖定期間家長可輸入密碼（預設 `Pin67074`）提前解鎖

## 文件

| 文件 | 說明 |
|------|------|
| [功能開發計劃](docs/development-plan.md) | 需求規格、邊界規則、技術選型（.NET 8 + WPF）、系統架構、開發階段（M1–M7）、已知限制 |
| [測試計劃](docs/test-plan.md) | 測試環境、縮時測試模式、單元測試（UT-01～UT-15）、手動測試案例（TC-01～TC-18）、驗收標準 |

## 專案結構

```
src/
  ScreenTimeManager.Core/      跨平台核心邏輯：計時狀態機、密碼驗證、設定與狀態持久化（net8.0）
  ScreenTimeManager.App/       WPF 常駐程式：Session 監聽、提醒視窗、強制鎖定覆蓋、系統匣（net8.0-windows，僅能在 Windows 建置）
  ScreenTimeManager.Settings/  家長設定 CLI 工具：改密碼、改時間參數、縮時測試模式（net8.0，跨平台）
tests/
  ScreenTimeManager.Core.Tests/ xUnit 單元測試（UT-01～UT-15）
deploy/
  install.ps1                  安裝主程式、鎖定資料夾權限、建立登入自動啟動排程
  install-watchdog-task.ps1    建立 watchdog 排程（每分鐘檢查程式是否存活）
  watchdog.ps1                 watchdog 排程實際執行的檢查/重啟腳本
  restrict-child-account.ps1   （選用）停用孩子帳戶的工作管理員，強化防規避
```

## 建置與測試

`ScreenTimeManager.Core` 與 `ScreenTimeManager.Settings` 不依賴 WPF，可跨平台建置測試：

```bash
dotnet build src/ScreenTimeManager.Core/ScreenTimeManager.Core.csproj
dotnet test tests/ScreenTimeManager.Core.Tests/ScreenTimeManager.Core.Tests.csproj
dotnet run --project src/ScreenTimeManager.Settings -- --show
```

`ScreenTimeManager.App`（WPF 主程式）使用 Windows 專屬 API（`Microsoft.Win32.SystemEvents`、
`System.Windows.Forms.NotifyIcon`、低階鍵盤 hook 等），**必須在安裝了 .NET 8 Desktop Runtime /
SDK 的 Windows 機器上建置與執行**：

```powershell
dotnet build src\ScreenTimeManager.App\ScreenTimeManager.App.csproj
dotnet publish src\ScreenTimeManager.App\ScreenTimeManager.App.csproj -c Release -r win-x64 --self-contained -o publish
```

> 本專案在 Linux 容器中開發：Core 與 Settings 兩個專案已在 Linux 上以 `dotnet build`／`dotnet test`
> 實際建置並通過全部單元測試；App（WPF）專案因 WPF SDK 僅隨 Windows 版 .NET SDK 提供，
> 在 Linux 上**無法編譯驗證**，其正確性僅透過程式碼審閱與型別／命名空間比對確認，
> 尚未在真正的 Windows 環境跑過。請在 Windows 上建置後依《測試計劃》完整驗證。

## 部署到孩子的電腦（需系統管理員權限）

```powershell
# 1. 發佈 Release 版本（見上）
# 2. 以系統管理員身分開啟 PowerShell，執行：
.\deploy\install.ps1 -ChildUserName "孩子的帳戶名稱" -PublishedAppPath "C:\path\to\publish"

# 3.（建議）強化防規避：停用孩子帳戶的工作管理員
.\deploy\restrict-child-account.ps1 -ChildUserName "孩子的帳戶名稱"

# 4. 修改預設密碼／時間參數（可選）
.\deploy\..\src\ScreenTimeManager.Settings\bin\Release\net8.0\ScreenTimeManager.Settings.exe --set-password "新密碼"
```

詳細的排程設計理由（為何以孩子帳戶互動執行而非 SYSTEM）與已知限制，見
[功能開發計劃 4.3 節](docs/development-plan.md#43-防規避設計)與
[第 6 節](docs/development-plan.md#6-已知限制與風險)。

## 目前狀態

M1–M7 已完成初版實作：計時核心與狀態機（23 個單元測試通過）、Session 監聽、提醒視窗、
強制鎖定覆蓋視窗與密碼解鎖、狀態持久化、系統匣、部署與 watchdog 腳本、家長設定工具。
尚待在真正的 Windows 環境完成建置與《測試計劃》TC-01～TC-18 的手動驗證。
