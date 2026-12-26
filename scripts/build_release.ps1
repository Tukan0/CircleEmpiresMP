$ErrorActionPreference = "Stop"

$Root = "d:\AI\CircleEmpiresMP"
$Version = "0.1.2"
$DistRoot = Join-Path $Root "dist"
$StageDir = Join-Path $DistRoot "CircleEmpiresMP_v$Version"
$PayloadDir = Join-Path $StageDir "payload"
$ZipOut = Join-Path $DistRoot "CircleEmpiresMP_v${Version}_Installer.zip"

$BepZipSrc = Join-Path $Root "downloads\BepInEx_win_x86_5.4.23.2.zip"
$BepCfgSrc = "F:\GOG Galaxy\Games\Circle Empires\BepInEx\config\BepInEx.cfg"
$PluginDllSrc = Join-Path $Root "src\CircleEmpiresMP.Plugin\bin\Release\net35\CircleEmpiresMP.Plugin.dll"
$ProtoDllSrc = Join-Path $Root "src\CircleEmpiresMP.Plugin\bin\Release\net35\CircleEmpiresMP.Protocol.dll"

Write-Output "=== 1. Building RefStub & Solution (Release) ==="
dotnet build (Join-Path $Root "src\RefStubs\UnityEngine.csproj") -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "RefStub build failed" }

dotnet build (Join-Path $Root "CircleEmpiresMP.sln") -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "Solution Release build failed" }

Write-Output "=== 2. Running Unit Tests (Release) ==="
dotnet test (Join-Path $Root "CircleEmpiresMP.sln") -c Release --no-build --verbosity minimal
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }

Write-Output "=== 3. Assembling Installer Package ==="
if (Test-Path $StageDir) { Remove-Item $StageDir -Recurse -Force }
if (Test-Path $ZipOut) { Remove-Item $ZipOut -Force }
New-Item -ItemType Directory -Force -Path $PayloadDir | Out-Null

foreach ($req in @($BepZipSrc, $BepCfgSrc, $PluginDllSrc, $ProtoDllSrc)) {
    if (-not (Test-Path $req)) { throw "Missing artifact: $req" }
}

Copy-Item (Join-Path $Root "installer\install_gui.ps1") $StageDir -Force
Copy-Item (Join-Path $Root "installer\Install_CircleEmpiresMP.bat") $StageDir -Force
Copy-Item (Join-Path $Root "installer\Uninstall_CircleEmpiresMP.bat") $StageDir -Force
Copy-Item (Join-Path $Root "README.md") (Join-Path $StageDir "README.txt") -Force

Copy-Item $BepZipSrc (Join-Path $PayloadDir "BepInEx_win_x86_5.4.23.2.zip") -Force
Copy-Item $BepCfgSrc (Join-Path $PayloadDir "BepInEx.cfg") -Force
Copy-Item $PluginDllSrc (Join-Path $PayloadDir "CircleEmpiresMP.Plugin.dll") -Force
Copy-Item $ProtoDllSrc (Join-Path $PayloadDir "CircleEmpiresMP.Protocol.dll") -Force

Write-Output "=== 4. Creating Distributable ZIP ==="
Compress-Archive -Path (Join-Path $StageDir "*") -DestinationPath $ZipOut -CompressionLevel Optimal -Force

$zipInfo = Get-Item $ZipOut
$kb = [Math]::Round($zipInfo.Length / 1024, 1)
Write-Output "DONE: $($zipInfo.FullName) ($kb KB)"
