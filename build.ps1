param([string]$PhoenixPointDir = 'C:\Program Files (x86)\Steam\steamapps\common\Phoenix Point')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$taskRoot = $PSScriptRoot
$taskSdk = Join-Path $PhoenixPointDir 'ModSDK\Assembly-CSharp.dll'
if(-not (Test-Path -LiteralPath $taskSdk)) { throw "Installed ModSDK not found at $taskSdk" }
& dotnet run --project (Join-Path $taskRoot 'tests\PhoenixBreach.Tests.csproj') -c Release -- (Join-Path $taskRoot 'planning-test-results.json')
if($LASTEXITCODE -ne 0) { throw 'Standalone tests failed.' }
& dotnet build (Join-Path $taskRoot 'src\Mod\PhoenixBreach.Mod.csproj') -c Release --nologo "-p:PhoenixPointDir=$PhoenixPointDir"
if($LASTEXITCODE -ne 0) { throw 'Native adapter compilation failed.' }
$taskDist = Join-Path $taskRoot 'dist'
$taskArtifacts = Join-Path $taskRoot 'artifacts'
New-Item -ItemType Directory -Path $taskDist,$taskArtifacts -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $taskRoot 'src\Mod\bin\Release\net472\PhoenixBreach.Native.dll') -Destination (Join-Path $taskDist 'PhoenixBreach.Native.dll') -Force
Copy-Item -LiteralPath (Join-Path $taskRoot 'src\Mod\meta.json') -Destination (Join-Path $taskDist 'meta.json') -Force
$taskPackage = Join-Path $taskArtifacts 'PhoenixBreach-0.1.0-preview.zip'
Compress-Archive -LiteralPath @((Join-Path $taskDist 'PhoenixBreach.Native.dll'),(Join-Path $taskDist 'meta.json'),(Join-Path $taskRoot 'README.md')) -DestinationPath $taskPackage -Force
$taskStatus = [ordered]@{
    scope='This code-only build invocation'
    checkedAt=(Get-Date).ToUniversalTime().ToString('o')
    build='Passed'
    standaloneTests=(Get-Content -LiteralPath (Join-Path $taskRoot 'planning-test-results.json') -Raw | ConvertFrom-Json).passed
    gameLaunched=$false
    uiControlled=$false
    deployed=$false
    consolidatedRuntimeVerified=$false
    sharedOpposingTimelineVerified=$false
    reactionConcurrencyVerified=$false
    package=$taskPackage
    dllSha256=(Get-FileHash -LiteralPath (Join-Path $taskDist 'PhoenixBreach.Native.dll') -Algorithm SHA256).Hash
}
$taskStatus | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $taskRoot 'build-status.json') -Encoding UTF8
Write-Output "Prepared $taskPackage"
Write-Output 'No game launch, UI control or runtime deployment performed.'

