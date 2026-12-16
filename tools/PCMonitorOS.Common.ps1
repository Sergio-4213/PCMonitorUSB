# Shared helpers for the PCMonitorOS tools. Windows PowerShell 5.1 compatible.
# Dot-source it:  . "$PSScriptRoot\..\PCMonitorOS.Common.ps1"

Set-StrictMode -Version 2.0

$script:PcmPackage   = 'com.pcmonitorusb'
$script:PcmAlias     = 'com.pcmonitorusb/com.pcmonitorusb.DedicatedHome'
$script:PcmStateRoot = Join-Path $env:LOCALAPPDATA 'PCMonitorUSB\pcmonitoros'
$script:PcmActionLog = Join-Path $script:PcmStateRoot 'actions.csv'

function Find-PcmAdb {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'PCMonitorUSB\platform-tools\adb.exe'),   # same adb the server uses (avoids adb server version fights)
        (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe')
    )
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'adb.exe não encontrado. Abra o PCMonitorServer uma vez (ele baixa o Platform-Tools oficial) ou instale o Android SDK.'
}

function Invoke-PcmAdb {
    param([Parameter(Mandatory)][string]$Serial, [Parameter(Mandatory)][string[]]$Arguments)
    $adb = Find-PcmAdb
    # Windows PowerShell 5.1 turns native stderr into ErrorRecords; with Stop they would throw.
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & $adb -s $Serial @Arguments 2>&1 | ForEach-Object { "$_" }
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previous }
    [pscustomobject]@{ ExitCode = $code; Output = ($output -join "`n").Trim() }
}

function Get-PcmShell {
    param([Parameter(Mandatory)][string]$Serial, [Parameter(Mandatory)][string]$Command)
    (Invoke-PcmAdb -Serial $Serial -Arguments @('shell', $Command)).Output
}

<#
 Selects exactly one physical USB device. Refuses network ADB, emulators, unauthorized devices,
 and ambiguity (several devices without -Serial). Optionally requires a model.
#>
function Select-PcmDevice {
    param([string]$Serial, [string]$ExpectedModel)
    $adb = Find-PcmAdb
    $lines = & $adb devices -l 2>$null | Select-Object -Skip 1 | Where-Object { $_ -match '\S' }
    $devices = foreach ($l in $lines) {
        $parts = $l -split '\s+'
        [pscustomobject]@{ Serial = $parts[0]; State = $parts[1]; Usb = ($parts[0] -notmatch ':' -and $parts[0] -notmatch '^(emulator-|adb-)') }
    }
    $usb = @($devices | Where-Object { $_.Usb })
    if ($Serial) { $usb = @($usb | Where-Object { $_.Serial -eq $Serial }) }
    if ($usb.Count -eq 0) { throw 'Nenhum Android conectado por USB foi encontrado (ADB por rede é ignorado de propósito).' }
    if ($usb.Count -gt 1) { throw ('Mais de um Android USB conectado: ' + (($usb | ForEach-Object Serial) -join ', ') + '. Informe -Serial.') }
    $dev = $usb[0]
    if ($dev.State -ne 'device') { throw "Dispositivo $($dev.Serial) está '$($dev.State)'. Desbloqueie a tela e autorize a depuração USB." }
    $model = Get-PcmShell -Serial $dev.Serial -Command 'getprop ro.product.model'
    $release = Get-PcmShell -Serial $dev.Serial -Command 'getprop ro.build.version.release'
    if ($ExpectedModel -and $model -ne $ExpectedModel) { throw "Modelo '$model' diferente do esperado '$ExpectedModel'. Nada foi alterado." }
    [pscustomobject]@{ Serial = $dev.Serial; Model = $model; Android = $release }
}

function Write-PcmAction {
    param([string]$Serial, [string]$Kind, [string]$Target, [string]$Before, [string]$After)
    if (-not (Test-Path $script:PcmStateRoot)) { New-Item -ItemType Directory -Force $script:PcmStateRoot | Out-Null }
    if (-not (Test-Path $script:PcmActionLog)) { 'Time,Serial,Kind,Target,Before,After' | Set-Content -Path $script:PcmActionLog -Encoding UTF8 }
    $row = '{0},{1},{2},{3},{4},{5}' -f (Get-Date -Format s), $Serial, $Kind, $Target, ($Before -replace ',', ';'), ($After -replace ',', ';')
    Add-Content -Path $script:PcmActionLog -Value $row -Encoding UTF8
}

function Get-PcmPackageState {
    param([Parameter(Mandatory)][string]$Serial, [Parameter(Mandatory)][string]$Package)
    $all = Get-PcmShell -Serial $Serial -Command "pm list packages -u $Package"
    if (-not ($all -split "`n" | Where-Object { $_.Trim() -eq "package:$Package" })) { return 'missing' }
    $enabled = Get-PcmShell -Serial $Serial -Command "pm list packages -e $Package"
    if ($enabled -split "`n" | Where-Object { $_.Trim() -eq "package:$Package" }) { return 'enabled' }
    return 'disabled'
}

<#
 Turns dedicated mode on/off through the app's DUMP-protected ProvisionReceiver
 (Android 8.1 does not let the shell enable another app's components directly).
 Returns the receiver answer, e.g. "dedicated=on".
#>
function Set-PcmDedicatedMode {
    param([Parameter(Mandatory)][string]$Serial, [Parameter(Mandatory)][bool]$Enabled)
    $action = if ($Enabled) { 'com.pcmonitorusb.action.ENABLE_DEDICATED' } else { 'com.pcmonitorusb.action.DISABLE_DEDICATED' }
    $r = Invoke-PcmAdb -Serial $Serial -Arguments @('shell', 'am', 'broadcast', '-f', '0x20', '-n', 'com.pcmonitorusb/.os.ProvisionReceiver', '-a', $action)
    if ($r.Output -match 'data="([^"]+)"') { return $Matches[1] }
    return $r.Output
}

function Read-PcmPackageList {
    param([Parameter(Mandatory)][string]$Path)
    foreach ($line in Get-Content -Path $Path -Encoding UTF8) {
        $clean = ($line -split '#', 2)[0].Trim()
        if (-not $clean) { continue }
        $reason = if ($line -match '#\s*(.+)$') { $Matches[1].Trim() } else { '' }
        [pscustomobject]@{ Package = $clean; Reason = $reason }
    }
}
