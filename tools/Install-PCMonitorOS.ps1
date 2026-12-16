<#
.SYNOPSIS
  Installs the panel APK and turns the connected Android into a PCMonitorOS dedicated panel.

.DESCRIPTION
  Steps (each reversible with tools\restore\Restore-PCMonitorOS.ps1):
    1. Installs/updates the APK (-Apk). If the installed copy has another signature or a higher
       versionCode, it stops and asks for -AllowReinstall (uninstall wipes only panel cache/PIN).
    2. Enables the HOME alias com.pcmonitorusb/.DedicatedHome and makes it the default launcher.
    3. Optional: -ReduceAnimations (0.5x) for a snappier panel on low-RAM hardware.
    4. Optional: -DisableKeyguard (only when no PIN/password is set: never removes a secure lock).
  DRY-RUN BY DEFAULT: pass -Apply to change the device.

.EXAMPLE
  .\Install-PCMonitorOS.ps1 -Apk ..\Android\app\build\outputs\apk\release\app-release.apk -Apply
#>
[CmdletBinding()]
param(
    [string]$Apk,
    [string]$Serial,
    [string]$ExpectedModel,
    [switch]$AllowReinstall,
    [switch]$ReduceAnimations,
    [switch]$DisableKeyguard,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PCMonitorOS.Common.ps1')

$device = Select-PcmDevice -Serial $Serial -ExpectedModel $ExpectedModel
$s = $device.Serial
Write-Host "Dispositivo: $($device.Model) (Android $($device.Android)) serial $s"
if (-not $Apply) { Write-Host 'SIMULAÇÃO — nada será alterado (use -Apply).' -ForegroundColor Cyan }

function Step([string]$Text) { Write-Host "-> $Text" -ForegroundColor Cyan }

# 1. APK -------------------------------------------------------------------------------------
if ($Apk) {
    $Apk = (Resolve-Path $Apk).Path
    Step "Instalar APK $Apk"
    if ($Apply) {
        $r = Invoke-PcmAdb -Serial $s -Arguments @('install', '-r', $Apk)
        if ($r.Output -notmatch 'Success') {
            if ($r.Output -match 'INSTALL_FAILED_UPDATE_INCOMPATIBLE|INSTALL_FAILED_VERSION_DOWNGRADE') {
                if (-not $AllowReinstall) {
                    throw "A cópia instalada tem outra assinatura ou versão maior ($($r.Output)). Repita com -AllowReinstall: o app será desinstalado (apaga só cache do painel e PIN administrativo) e reinstalado."
                }
                Step 'Desinstalando a cópia incompatível e reinstalando'
                Invoke-PcmAdb -Serial $s -Arguments @('uninstall', $script:PcmPackage) | Out-Null
                $r = Invoke-PcmAdb -Serial $s -Arguments @('install', $Apk)
            }
            if ($r.Output -notmatch 'Success') { throw "Falha ao instalar o APK: $($r.Output)" }
        }
        $ver = Get-PcmShell -Serial $s -Command "dumpsys package $script:PcmPackage | grep versionName"
        Write-PcmAction -Serial $s -Kind 'apk' -Target $script:PcmPackage -Before '' -After $ver.Trim()
        Write-Host "   Instalado: $($ver.Trim())"
    }
}

# 2. Dedicated HOME ----------------------------------------------------------------------------
$currentHome = Get-PcmShell -Serial $s -Command 'cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME | tail -n 1'
Step "Ativar modo dedicado (launcher atual: $currentHome)"
if ($Apply) {
    $r = Set-PcmDedicatedMode -Serial $s -Enabled $true
    if ($r -notmatch 'dedicated=on') { throw "Não foi possível ativar o modo dedicado: $r" }
    Write-PcmAction -Serial $s -Kind 'home' -Target $script:PcmAlias -Before $currentHome -After 'enabled'
    $r = Invoke-PcmAdb -Serial $s -Arguments @('shell', 'cmd', 'package', 'set-home-activity', $script:PcmAlias)
    Write-Host "   set-home-activity: $($r.Output)"
    $newHome = Get-PcmShell -Serial $s -Command 'cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME | tail -n 1'
    Write-Host "   Launcher padrão agora: $newHome"
    if ($newHome -notmatch 'pcmonitorusb') { Write-Warning 'O Android ainda não aponta para o PCMonitorOS; ao apertar Home escolha PCMonitorOS > Sempre.' }
}

# 3. Animations --------------------------------------------------------------------------------
if ($ReduceAnimations) {
    foreach ($key in 'window_animation_scale', 'transition_animation_scale', 'animator_duration_scale') {
        $before = Get-PcmShell -Serial $s -Command "settings get global $key"
        $current = 0.0
        if ([double]::TryParse($before, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$current) -and $current -le 0.5) {
            Write-Host "   $key já está em $before (nada a reduzir)"
            continue
        }
        Step "settings global $key : $before -> 0.5"
        if ($Apply) {
            Invoke-PcmAdb -Serial $s -Arguments @('shell', 'settings', 'put', 'global', $key, '0.5') | Out-Null
            Write-PcmAction -Serial $s -Kind 'setting-global' -Target $key -Before $before -After '0.5'
        }
    }
}

# 4. Keyguard ----------------------------------------------------------------------------------
if ($DisableKeyguard) {
    $secure = Get-PcmShell -Serial $s -Command 'dumpsys window policy | grep -m1 -o "secure=[a-z]*"'
    if ($secure -match 'secure=true') {
        Write-Warning 'O aparelho tem PIN/senha de tela: o bloqueio seguro NÃO será removido. O painel aparece sobre ele mesmo assim.'
    } else {
        $before = Get-PcmShell -Serial $s -Command 'locksettings get-disabled'
        Step "Desativar tela de bloqueio sem senha (atual disabled=$before)"
        if ($Apply -and $before -ne 'true') {
            Invoke-PcmAdb -Serial $s -Arguments @('shell', 'locksettings', 'set-disabled', 'true') | Out-Null
            Write-PcmAction -Serial $s -Kind 'keyguard' -Target 'disabled' -Before $before -After 'true'
        }
    }
}

if ($Apply) {
    Invoke-PcmAdb -Serial $s -Arguments @('shell', 'am', 'start', '-a', 'android.intent.action.MAIN', '-c', 'android.intent.category.HOME') | Out-Null
    Write-Host 'PCMonitorOS configurado. Para sair: segure o logo do painel por 3 s > PIN > Desativar modo dedicado, ou rode tools\restore\Restore-PCMonitorOS.ps1.' -ForegroundColor Green
}
