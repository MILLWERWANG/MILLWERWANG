#Requires -RunAsAdministrator
<#
    .SYNOPSIS
    停用孩子帳戶的工作管理員（Task Manager），降低孩子直接結束
    ScreenTimeManager.App 行程的可能性。

    .DESCRIPTION
    development-plan.md 4.3 節已說明：單靠「孩子是標準使用者」這件事，並不能阻止使用者
    在工作管理員裡結束「自己帳戶底下執行的」行程（結束自己行程不需要系統管理員權限）。
    真正有效的防護是透過原則（Policy）停用工作管理員本身，這是本腳本的目的。
    此設定寫入孩子帳戶登錄檔（NTUSER.DAT）的 Policies\System 機碼下的 DisableTaskMgr，
    只有系統管理員能修改，孩子帳戶登入後開啟工作管理員會直接顯示「已被系統管理員停用」。

    此為選擇性的加強措施，執行前請確認你了解其影響：孩子將完全無法使用工作管理員
    （包含查看效能、結束其他無關程式等）。若只想單純限制本工具被結束，
    可考慮改用協力廠商的 AppLocker／Software Restriction Policy 做更精細的規則，
    此腳本不涵蓋該做法。

    .PARAMETER ChildUserName
    孩子的 Windows 帳戶名稱。

    .PARAMETER Undo
    還原設定，重新允許工作管理員。
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$ChildUserName,

    [switch]$Undo
)

$ErrorActionPreference = "Stop"

$childSid = (New-Object System.Security.Principal.NTAccount($ChildUserName)).Translate([System.Security.Principal.SecurityIdentifier]).Value
$hiveLoaded = $false
$hiveKeyName = "TempHive_ScreenTimeManager"

$profilePath = (Get-CimInstance Win32_UserProfile | Where-Object { $_.SID -eq $childSid }).LocalPath
if (-not $profilePath) {
    throw "找不到 $ChildUserName 的使用者設定檔路徑，請確認帳戶名稱是否正確、且該帳戶至少登入過一次。"
}

$loadedHiveRoot = "Registry::HKEY_USERS\$childSid"
if (-not (Test-Path $loadedHiveRoot)) {
    $ntUserDat = Join-Path $profilePath "NTUSER.DAT"
    & reg.exe load "HKU\$hiveKeyName" "$ntUserDat" | Out-Null
    $hiveLoaded = $true
    $loadedHiveRoot = "Registry::HKEY_USERS\$hiveKeyName"
}

try {
    $policyKey = Join-Path $loadedHiveRoot "Software\Microsoft\Windows\CurrentVersion\Policies\System"
    New-Item -Path $policyKey -Force | Out-Null

    if ($Undo) {
        Remove-ItemProperty -Path $policyKey -Name "DisableTaskMgr" -ErrorAction SilentlyContinue
        Write-Host "已還原：$ChildUserName 帳戶可再次使用工作管理員。"
    }
    else {
        Set-ItemProperty -Path $policyKey -Name "DisableTaskMgr" -Value 1 -Type DWord
        Write-Host "已停用：$ChildUserName 帳戶登入後將無法開啟工作管理員。"
    }
}
finally {
    if ($hiveLoaded) {
        [gc]::Collect()
        [gc]::WaitForPendingFinalizers()
        & reg.exe unload "HKU\$hiveKeyName" | Out-Null
    }
}

Write-Host "設定於 $ChildUserName 下次登入（或重新登入）後生效。"
