param(
    [string]$GameDir = $env:CIRCLE_EMPIRES_DIR
)

$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$Version = "0.3.0-beta.1"
$DistRoot = Join-Path $Root "dist"
$StageDir = Join-Path $DistRoot "CircleEmpiresMP_v$Version"
$PayloadDir = Join-Path $StageDir "payload"
$ZipOut = Join-Path $DistRoot "CircleEmpiresMP_v${Version}_Installer.zip"

function Resolve-GameDir([string]$rootDir, [string]$explicitDir) {
    if (-not [string]::IsNullOrWhiteSpace($explicitDir)) { return $explicitDir }

    $userProps = Join-Path $rootDir "Directory.Build.user.props"
    if (Test-Path $userProps) {
        try {
            [xml]$xml = Get-Content -Path $userProps -Raw
            $gd = $xml.SelectSingleNode("//GameDir")
            if ($gd -and -not [string]::IsNullOrWhiteSpace($gd.InnerText)) {
                return $gd.InnerText.Trim()
            }
        } catch {}
    }

    foreach ($regPath in @(
        "HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\1625340469",
        "HKLM:\SOFTWARE\GOG.com\Games\1625340469"
    )) {
        try {
            if (Test-Path $regPath) {
                $p = (Get-ItemProperty -Path $regPath -Name "path" -ErrorAction SilentlyContinue).path
                if ($p -and (Test-Path $p)) { return $p }
            }
        } catch {}
    }

    foreach ($regPath in @(
        "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam",
        "HKLM:\SOFTWARE\Valve\Steam"
    )) {
        try {
            if (Test-Path $regPath) {
                $sp = (Get-ItemProperty -Path $regPath -Name "InstallPath" -ErrorAction SilentlyContinue).InstallPath
                if ($sp) {
                    $cand = Join-Path $sp "steamapps\common\Circle Empires"
                    if (Test-Path $cand) { return $cand }
                }
            }
        } catch {}
    }

    return ""
}

$GameDir = Resolve-GameDir -rootDir $Root -explicitDir $GameDir
if ([string]::IsNullOrWhiteSpace($GameDir) -or -not (Test-Path $GameDir)) {
    throw "Circle Empires game directory not found. Pass -GameDir '<path>' or set CIRCLE_EMPIRES_DIR / Directory.Build.user.props."
}

$BepZipSrc = Join-Path $Root "downloads\BepInEx_win_x86_5.4.23.2.zip"
$BepCfgSrc = Join-Path $GameDir "BepInEx\config\BepInEx.cfg"
$PluginDllSrc = Join-Path $Root "src\CircleEmpiresMP.Plugin\bin\Release\net35\CircleEmpiresMP.Plugin.dll"
$ProtoDllSrc = Join-Path $Root "src\CircleEmpiresMP.Plugin\bin\Release\net35\CircleEmpiresMP.Protocol.dll"

Write-Output "=== 1. Building RefStub & Solution (Release) ==="
dotnet build (Join-Path $Root "src\RefStubs\UnityEngine.csproj") -c Release --no-restore "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw "RefStub build failed" }

dotnet build (Join-Path $Root "CircleEmpiresMP.sln") -c Release --no-restore "-p:GameDir=$GameDir"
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
Copy-Item (Join-Path $Root "LICENSE") (Join-Path $StageDir "LICENSE.txt") -Force
Copy-Item (Join-Path $Root "THIRD_PARTY_LICENSES.txt") (Join-Path $StageDir "THIRD_PARTY_LICENSES.txt") -Force

Copy-Item $BepZipSrc (Join-Path $PayloadDir "BepInEx_win_x86_5.4.23.2.zip") -Force
Copy-Item $BepCfgSrc (Join-Path $PayloadDir "BepInEx.cfg") -Force
Copy-Item $PluginDllSrc (Join-Path $PayloadDir "CircleEmpiresMP.Plugin.dll") -Force
Copy-Item $ProtoDllSrc (Join-Path $PayloadDir "CircleEmpiresMP.Protocol.dll") -Force

Write-Output "=== 4. Creating Distributable ZIP ==="
Compress-Archive -Path (Join-Path $StageDir "*") -DestinationPath $ZipOut -CompressionLevel Optimal -Force

$zipInfo = Get-Item $ZipOut
$kb = [Math]::Round($zipInfo.Length / 1024, 1)
Write-Output "DONE: $($zipInfo.FullName) ($kb KB)"
