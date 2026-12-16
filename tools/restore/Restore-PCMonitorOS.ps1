<#
.SYNOPSIS
  Undoes PCMonitorOS changes on the connected Android using the action log.

.DESCRIPTION
  Re-enables every package the debloat script disabled, restores changed global settings,
  disables the PCMonitorOS HOME alias (the manufacturer launcher becomes the home screen again)
  and restores the keyguard flag. Optionally -BaselineDir re-enables any package that was enabled
  in a saved baseline but is disabled now (covers changes made outside these scripts).
  DRY-RUN BY DEFAULT: pass -Apply to change the device. Does not uninstall the panel app.
#>
[CmdletBinding()]
param(
    [string]$Serial,
    [string]$BaselineDir,
    [switch]$KeepDedicatedMode,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PCMonitorOS.Common.ps1')

$device = Select-PcmDevice -Serial $Serial
$s = $device.Serial
Write-Host "Dispositivo: $($device.Model) serial $s"
if (-not $Apply) { Write-Host 'SIMULAÇÃO — nada será alterado (use -Apply).' -ForegroundColor Cyan }

$actions = @()
if (Test-Path $script:PcmActionLog) {
    $actions = @(Import-Csv -Path $script:PcmActionLog | Where-Object { $_.Serial -eq $s })
}
Write-Host "$($actions.Count) ação(ões) registradas para este aparelho."

# Packages (newest first, each once)
$packages = $actions | Where-Object { $_.Kind -eq 'package' -and $_.After -eq 'disabled' } | ForEach-Object Target | Select-Object -Unique
if ($BaselineDir) {
    $baselineEnabled = Get-Content (Join-Path $BaselineDir 'packages-enabled.txt') | ForEach-Object { $_ -replace '^package:', '' }
    $nowDisabled = (Get-PcmShell -Serial $s -Command 'pm list packages -d') -split "`n" | ForEach-Object { $_.Trim() -replace '^package:', '' }
    $packages = @($packages) + @($nowDisabled | Where-Object { $baselineEnabled -contains $_ }) | Select-Object -Unique
}
foreach ($p in $packages) {
    $state = Get-PcmPackageState -Serial $s -Package $p
    if ($state -ne 'disabled') { continue }
    Write-Host "  reativar $p"
    if ($Apply) {
        Invoke-PcmAdb -Serial $s -Arguments @('shell', 'pm', 'enable', $p) | Out-Null
        Write-PcmAction -Serial $s -Kind 'restore-package' -Target $p -Before 'disabled' -After (Get-PcmPackageState -Serial $s -Package $p)
    }
}

# Global settings
foreach ($a in ($actions | Where-Object Kind -eq 'setting-global')) {
    $value = if ($a.Before -and $a.Before -ne 'null') { $a.Before } else { '1' }
    Write-Host "  settings global $($a.Target) -> $value"
    if ($Apply) { Invoke-PcmAdb -Serial $s -Arguments @('shell', 'settings', 'put', 'global', $a.Target, $value) | Out-Null }
}

# Keyguard
foreach ($a in ($actions | Where-Object Kind -eq 'keyguard')) {
    if ($a.Before -eq 'false') {
        Write-Host '  tela de bloqueio -> ativada'
        if ($Apply) { Invoke-PcmAdb -Serial $s -Arguments @('shell', 'locksettings', 'set-disabled', 'false') | Out-Null }
    }
}

# Dedicated mode
if (-not $KeepDedicatedMode) {
    Write-Host "  desativar modo dedicado ($script:PcmAlias)"
    if ($Apply) {
        Set-PcmDedicatedMode -Serial $s -Enabled $false | Out-Host
        Write-PcmAction -Serial $s -Kind 'restore-home' -Target $script:PcmAlias -Before 'enabled' -After 'disabled'
        Invoke-PcmAdb -Serial $s -Arguments @('shell', 'am', 'start', '-a', 'android.intent.action.MAIN', '-c', 'android.intent.category.HOME') | Out-Null
    }
}
if ($Apply) { Write-Host 'Restauração concluída. Reinicie o aparelho para confirmar.' -ForegroundColor Green }
