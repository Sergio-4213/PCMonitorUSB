<#
.SYNOPSIS
  Reversible, staged debloat for a PCMonitorOS panel.

.DESCRIPTION
  Disables (pm disable-user --user 0) the packages listed in a stage file. Never uninstalls,
  never touches packages listed in protected.txt, refuses ambiguous device selection, and logs
  every change so tools\restore\Restore-PCMonitorOS.ps1 can undo it.
  DRY-RUN BY DEFAULT: pass -Apply to change the device.

.EXAMPLE
  .\Invoke-PCMonitorOSDebloat.ps1 -Stage 1                      # simulation
  .\Invoke-PCMonitorOSDebloat.ps1 -Stage 1 -Apply -ExpectedModel SM-J410G
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet(1, 2, 3)][int]$Stage,
    [string]$Serial,
    [string]$ExpectedModel,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PCMonitorOS.Common.ps1')

$files = @{ 1 = 'stage1-safe.txt'; 2 = 'stage2-nosim.txt'; 3 = 'stage3-google.txt' }
$device = Select-PcmDevice -Serial $Serial -ExpectedModel $ExpectedModel
Write-Host "Dispositivo: $($device.Model) (Android $($device.Android)) serial $($device.Serial)"

# Stage preconditions -----------------------------------------------------------------------
if ($Stage -eq 2) {
    $sim = Get-PcmShell -Serial $device.Serial -Command 'getprop gsm.sim.state'
    if ($sim -notmatch '^(ABSENT|NOT_READY|UNKNOWN)(,(ABSENT|NOT_READY|UNKNOWN))*$') {
        throw "Etapa 2 é só para aparelho sem chip. gsm.sim.state='$sim'. Nada foi alterado."
    }
}
if ($Stage -eq 3) {
    $accounts = Get-PcmShell -Serial $device.Serial -Command 'dumpsys account'
    # Only real accounts ("Account {name=..., type=com.google}"), not the authenticator registry.
    if ($accounts -match 'Account \{name=[^}]*type=com\.google') {
        throw 'Ainda existe uma conta Google no aparelho. Remova-a em Configurações > Contas antes da etapa 3. Nada foi alterado.'
    }
}

$protected = @(Read-PcmPackageList -Path (Join-Path $PSScriptRoot 'protected.txt') | ForEach-Object Package)
$list = @(Read-PcmPackageList -Path (Join-Path $PSScriptRoot $files[$Stage]))
$mode = if ($Apply) { 'APLICANDO' } else { 'SIMULAÇÃO (use -Apply para executar)' }
Write-Host "Etapa $Stage — $mode — $($list.Count) pacotes" -ForegroundColor Cyan

$changed = 0
foreach ($item in $list) {
    if ($protected -contains $item.Package) {
        Write-Host ("  PROTEGIDO  {0}  (ignorado)" -f $item.Package) -ForegroundColor Yellow
        continue
    }
    $state = Get-PcmPackageState -Serial $device.Serial -Package $item.Package
    if ($state -ne 'enabled') {
        Write-Host ("  {0,-9} {1}" -f $state, $item.Package) -ForegroundColor DarkGray
        continue
    }
    if (-not $Apply) {
        Write-Host ("  desativar {0}  — {1}" -f $item.Package, $item.Reason)
        continue
    }
    $r = Invoke-PcmAdb -Serial $device.Serial -Arguments @('shell', 'pm', 'disable-user', '--user', '0', $item.Package)
    $after = Get-PcmPackageState -Serial $device.Serial -Package $item.Package
    if ($after -eq 'disabled') {
        Write-PcmAction -Serial $device.Serial -Kind 'package' -Target $item.Package -Before 'enabled' -After 'disabled'
        Write-Host ("  OK        {0}" -f $item.Package) -ForegroundColor Green
        $changed++
    } else {
        Write-Host ("  FALHOU    {0}: {1}" -f $item.Package, $r.Output) -ForegroundColor Red
    }
}

if ($Apply) {
    Write-Host "$changed pacote(s) desativado(s). Registro: $script:PcmActionLog"
    Write-Host 'Reinicie o aparelho e confirme que o painel volta sozinho antes da próxima etapa.'
}
