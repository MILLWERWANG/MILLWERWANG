#Requires -RunAsAdministrator
<#
    .SYNOPSIS
    建立 watchdog 排程：每分鐘檢查 ScreenTimeManager.App 是否還在孩子的桌面工作階段中執行，
    若孩子透過工作管理員或其他方式強制結束程式，1 分鐘內會在其桌面被自動重啟
    （development-plan.md M7 防規避設計）。以孩子帳戶互動執行的原因與 install.ps1 相同：
    避免 Session 0 Isolation 導致視窗無法顯示；排程登錄本身仍受管理員保護，孩子無法刪除。
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ChildUserName,

    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$ErrorActionPreference = "Stop"

$watchdogScript = Join-Path $PSScriptRoot "watchdog.ps1"

$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date) -RepetitionInterval (New-TimeSpan -Minutes 1) -RepetitionDuration ([TimeSpan]::MaxValue)
$action = New-ScheduledTaskAction -Execute "powershell.exe" `
    -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$watchdogScript`" -ExePath `"$ExePath`""
$principal = New-ScheduledTaskPrincipal -UserId $ChildUserName -LogonType Interactive -RunLevel Limited
# 只有孩子帳戶已登入時才需要（也才可能）補起互動視窗，因此設定「僅在使用者登入時執行」。
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -RunOnlyIfLoggedOn

Register-ScheduledTask -TaskName "ScreenTimeManager-Watchdog" `
    -Trigger $trigger -Action $action -Principal $principal -Settings $settings -Force | Out-Null

Write-Host "watchdog 排程已建立：ScreenTimeManager-Watchdog（每分鐘檢查一次，僅在 $ChildUserName 登入時執行）"
