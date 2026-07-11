<#
    .SYNOPSIS
    由 ScreenTimeManager-Watchdog 排程呼叫：若 ScreenTimeManager.App 沒有在執行中，就重新啟動它。
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$processName = [System.IO.Path]::GetFileNameWithoutExtension($ExePath)
$running = Get-Process -Name $processName -ErrorAction SilentlyContinue

if (-not $running) {
    Start-Process -FilePath $ExePath
}
