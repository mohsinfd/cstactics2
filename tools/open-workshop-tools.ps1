[CmdletBinding()]
param(
    [string]$Cs2Root = "C:\Program Files (x86)\Steam\steamapps\common\Counter-Strike Global Offensive"
)

$ErrorActionPreference = "Stop"

$cs2Exe = Join-Path $Cs2Root "game\bin\win64\cs2.exe"
if (-not (Test-Path -LiteralPath $cs2Exe)) {
    throw "Could not find CS2 executable: $cs2Exe"
}

Get-Process cs2 -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

Write-Host "Launching CS2 Workshop Tools with addon selected..."
Write-Host "Open addon: cs2_tactical_execute"
Write-Host "Open map:   maps/cte_banana_execute.vmap"

Start-Process -FilePath $cs2Exe -ArgumentList "-tools -addon cs2_tactical_execute -steam -retail" -WorkingDirectory (Split-Path -Parent $cs2Exe)
