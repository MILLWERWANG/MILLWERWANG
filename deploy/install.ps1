#Requires -RunAsAdministrator
<#
    .SYNOPSIS
    部署「Windows 兒童螢幕使用時間管理工具」：安裝檔案、鎖定資料夾權限、
    建立開機自啟排程與 watchdog 排程。

    .DESCRIPTION
    技術說明（為何排程要「以孩子帳戶執行」而非「以 SYSTEM 執行」）：
    Windows 自 Vista 起有 Session 0 Isolation，若排程以 SYSTEM 身分執行，
    程式會在使用者看不到的 Session 0 背景執行，WPF 視窗（提醒/強制鎖定畫面）將不會顯示
    在孩子的桌面上，整個工具就形同虛設。因此本腳本改採「以管理員身分*登錄*排程，
    但排程動作以孩子帳戶身分*互動執行*」：
      - 排程本身的登錄檔（存於 C:\Windows\System32\Tasks）僅系統管理員可修改/刪除，
        孩子帳戶登入後開啟工作排程器也無法停用或刪除此排程（存取被拒）。
      - 排程動作則以孩子帳戶的登入工作階段執行，因此視窗能正常顯示在孩子的桌面上。
    這是家用情境下，在「畫面必須顯示給孩子看」與「開機啟動設定不被孩子關閉」
    兩個需求間的正確折衷，細節見 development-plan.md 4.3 節。

    .PARAMETER ChildUserName
    孩子的 Windows 帳戶名稱（標準使用者）。工具只在此帳戶登入時自動啟動。

    .PARAMETER PublishedAppPath
    已發佈的 ScreenTimeManager.App.exe 所在資料夾（dotnet publish 的輸出目錄）。

    .EXAMPLE
    .\install.ps1 -ChildUserName "kid" -PublishedAppPath "C:\Publish\ScreenTimeManager.App"
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ChildUserName,

    [Parameter(Mandatory = $true)]
    [string]$PublishedAppPath
)

$ErrorActionPreference = "Stop"

$installDir = "$env:ProgramFiles\ScreenTimeManager"
$dataDir = "$env:ProgramData\ScreenTimeManager"
$stateFile = Join-Path $dataDir "state.json"
$exePath = Join-Path $installDir "ScreenTimeManager.App.exe"

Write-Host "1/5 複製程式檔案到 $installDir"
New-Item -ItemType Directory -Path $installDir -Force | Out-Null
Copy-Item -Path (Join-Path $PublishedAppPath "*") -Destination $installDir -Recurse -Force

Write-Host "2/5 建立資料夾 $dataDir（預設孩子帳戶僅可讀取，config.json 密碼/參數設定僅管理員可寫）"
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
$acl = Get-Acl $dataDir
$acl.SetAccessRuleProtection($true, $false)
$acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule(
    "BUILTIN\Administrators", "FullControl", "ContainerInherit,ObjectInherit", "None", "Allow")))
$acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule(
    "NT AUTHORITY\SYSTEM", "FullControl", "ContainerInherit,ObjectInherit", "None", "Allow")))
$acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule(
    $ChildUserName, "ReadAndExecute", "ContainerInherit,ObjectInherit", "None", "Allow")))
Set-Acl -Path $dataDir -AclObject $acl

Write-Host "3/5 預先建立 state.json 並單獨授權孩子帳戶可寫入（程式需要每 30 秒自行存檔計時進度）"
if (-not (Test-Path $stateFile)) {
    Set-Content -Path $stateFile -Value "{}" -Encoding UTF8
}
$stateAcl = Get-Acl $stateFile
$stateAcl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule(
    $ChildUserName, "Modify", "Allow")))
Set-Acl -Path $stateFile -AclObject $stateAcl

Write-Host "4/5 建立登入自動啟動排程（孩子帳戶登入時，於其互動桌面執行；排程登錄本身僅管理員可改）"
$logonTrigger = New-ScheduledTaskTrigger -AtLogOn -User $ChildUserName
$logonAction = New-ScheduledTaskAction -Execute $exePath
$principal = New-ScheduledTaskPrincipal -UserId $ChildUserName -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)

Register-ScheduledTask -TaskName "ScreenTimeManager-Startup" `
    -Trigger $logonTrigger -Action $logonAction -Principal $principal -Settings $settings -Force | Out-Null

Write-Host "5/5 建立 watchdog 排程（每分鐘檢查程式是否存活，若被結束則於孩子桌面自動重啟）"
& (Join-Path $PSScriptRoot "install-watchdog-task.ps1") -ChildUserName $ChildUserName -ExePath $exePath

Write-Host ""
Write-Host "部署完成。建議接著執行 restrict-child-account.ps1 停用孩子帳戶的工作管理員，"
Write-Host "強化「無法輕易結束程式」的防護（單靠帳戶權限無法阻止使用者結束自己的行程）。"
Write-Host "請重新登入 $ChildUserName 帳戶以啟動工具，或手動執行：$exePath"
