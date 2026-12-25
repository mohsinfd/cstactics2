[CmdletBinding()]
param(
    [string]$SteamExe = "C:\Program Files (x86)\Steam\steam.exe",
    [string]$Cs2Root = "C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive",
    [string]$Cs2Exe = "",
    [switch]$NoLaunch,
    [switch]$CloseWorkshopTools
)

$ErrorActionPreference = "Stop"

$workspaceRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$installScript = Join-Path $workspaceRoot "tools\install-official-inferno-cfg.ps1"
$cfgTarget = Join-Path $Cs2Root "game\csgo\cfg\cte_inferno_tactical_spike.cfg"

if (-not (Test-Path -LiteralPath $installScript)) {
    throw "Missing install script: $installScript"
}

& $installScript -Cs2Root $Cs2Root -Generate

if (-not (Test-Path -LiteralPath $cfgTarget)) {
    throw "Cfg was not installed: $cfgTarget"
}

Write-Host ""
Write-Host "CS2 cfg is installed:"
Write-Host "  $cfgTarget"
Write-Host ""
Write-Host "When CS2 opens, the launch options will try to run:"
Write-Host "  map de_inferno"
Write-Host "  exec cte_inferno_tactical_spike"
Write-Host ""
Write-Host "After Inferno finishes loading, open the console and paste:"
Write-Host "  cte_view"
Write-Host ""
Write-Host "If CS2 lands at the main menu instead, paste:"
Write-Host "  map de_inferno; exec cte_inferno_tactical_spike"
Write-Host ""

if ($NoLaunch) {
    exit 0
}

$cs2Processes = Get-CimInstance Win32_Process -Filter "Name = 'cs2.exe'" -ErrorAction SilentlyContinue
$toolProcesses = @($cs2Processes | Where-Object { $_.CommandLine -match '(^|\s)-tools(\s|$)' })
if ($toolProcesses.Count -gt 0) {
    if (-not $CloseWorkshopTools) {
        Write-Host "CS2 Workshop Tools is currently running, so normal CS2 will not reliably open the visual spike."
        Write-Host "Close Hammer / Workshop Tools, then rerun this script, or run:"
        Write-Host "  powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -CloseWorkshopTools"
        exit 2
    }

    foreach ($process in $toolProcesses) {
        Stop-Process -Id $process.ProcessId -Force
    }
    Start-Sleep -Seconds 2
}

if (-not (Test-Path -LiteralPath $SteamExe)) {
    throw "Missing Steam executable: $SteamExe"
}

$resolvedCs2Exe = if ($Cs2Exe) {
    $Cs2Exe
} else {
    Join-Path $Cs2Root "game\bin\win64\cs2.exe"
}

$launchArgs = @(
    "-applaunch", "730",
    "-console",
    "+map", "de_inferno",
    "+exec", "cte_inferno_tactical_spike"
)

Start-Process -FilePath $SteamExe -ArgumentList $launchArgs
Start-Sleep -Seconds 8

if (Get-Process cs2 -ErrorAction SilentlyContinue) {
    Write-Host "Launched CS2 through Steam."
    exit 0
}

if (-not (Test-Path -LiteralPath $resolvedCs2Exe)) {
    throw "Steam did not start CS2, and the direct CS2 executable is missing: $resolvedCs2Exe"
}

$directArgs = @(
    "-steam",
    "-console",
    "+map", "de_inferno",
    "+exec", "cte_inferno_tactical_spike"
)

Start-Process -FilePath $resolvedCs2Exe -WorkingDirectory (Split-Path -Parent $resolvedCs2Exe) -ArgumentList $directArgs
Write-Host "Steam did not spawn CS2, so launched CS2 directly."
