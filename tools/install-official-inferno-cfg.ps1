[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Cs2Root = "C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive",
    [switch]$Generate
)

$ErrorActionPreference = "Stop"

$workspaceRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$cfgSource = Join-Path $workspaceRoot "official-inferno\cfg\cte_inferno_tactical_spike.cfg"
$cfgTargetDir = Join-Path $Cs2Root "game\csgo\cfg"
$cfgTarget = Join-Path $cfgTargetDir "cte_inferno_tactical_spike.cfg"

if ($Generate) {
    & node (Join-Path $workspaceRoot "tools\generate-official-inferno-cfg.mjs")
}

foreach ($path in @($cfgSource, $cfgTargetDir)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required path does not exist: $path"
    }
}

if ($PSCmdlet.ShouldProcess($cfgTarget, "Install official Inferno tactical spike cfg")) {
    Copy-Item -LiteralPath $cfgSource -Destination $cfgTarget -Force
}

Write-Host "Installed official Inferno tactical spike cfg:"
Write-Host "  source: $cfgSource"
Write-Host "  target: $cfgTarget"
