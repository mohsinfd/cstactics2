[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Cs2Root = "C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive"
)

$ErrorActionPreference = "Stop"

$workspaceRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$sourceAddonRoot = Join-Path $workspaceRoot "addon"
$contentSource = Join-Path $sourceAddonRoot "content\csgo_addons\cs2_tactical_execute"
$gameSource = Join-Path $sourceAddonRoot "game\csgo_addons\cs2_tactical_execute"

$contentTargetRoot = Join-Path $Cs2Root "content\csgo_addons"
$gameTargetRoot = Join-Path $Cs2Root "game\csgo_addons"
$contentTarget = Join-Path $contentTargetRoot "cs2_tactical_execute"
$gameTarget = Join-Path $gameTargetRoot "cs2_tactical_execute"

foreach ($path in @($contentSource, $gameSource, $contentTargetRoot, $gameTargetRoot)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required path does not exist: $path"
    }
}

function Copy-Tree {
    param(
        [string]$Source,
        [string]$Target
    )

    if ($PSCmdlet.ShouldProcess($Target, "Mirror CS2 Tactical Execute addon files")) {
        New-Item -ItemType Directory -Force -Path $Target | Out-Null
        Get-ChildItem -LiteralPath $Source -Force | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $Target -Recurse -Force
        }
    }
}

Copy-Tree -Source $contentSource -Target $contentTarget
Copy-Tree -Source $gameSource -Target $gameTarget

Write-Host "Installed CS2 Tactical Execute addon scaffold:"
Write-Host "  content: $contentTarget"
Write-Host "  game:    $gameTarget"
