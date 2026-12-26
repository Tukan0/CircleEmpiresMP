param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [string]$Repo = "Tukan0/CircleEmpiresMP",
    [switch]$SkipPush
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$CleanVer = $Version.TrimStart('v', 'V')

Write-Host "=== Publishing CircleEmpiresMP v$CleanVer ==="

# 1. Sync versions across project files
$filesToPatch = @(
    @{ Path = "$Root\src\CircleEmpiresMP.Plugin\Plugin.cs"; Pattern = 'PluginVersion = "[^"]+"'; Repl = "PluginVersion = `"$CleanVer`"" },
    @{ Path = "$Root\src\CircleEmpiresMP.Plugin\CircleEmpiresMP.Plugin.csproj"; Pattern = '<Version>[^<]+</Version>'; Repl = "<Version>$CleanVer</Version>" },
    @{ Path = "$Root\src\CircleEmpiresMP.Protocol\CircleEmpiresMP.Protocol.csproj"; Pattern = '<Version>[^<]+</Version>'; Repl = "<Version>$CleanVer</Version>" },
    @{ Path = "$Root\installer\install_gui.ps1"; Pattern = '\$ModVersion = "[^"]+"'; Repl = "`$ModVersion = `"$CleanVer`"" },
    @{ Path = "$Root\scripts\build_release.ps1"; Pattern = '\$Version = "[^"]+"'; Repl = "`$Version = `"$CleanVer`"" }
)
foreach ($fp in $filesToPatch) {
    $txt = Get-Content -Path $fp.Path -Raw
    $updated = [regex]::Replace($txt, $fp.Pattern, $fp.Repl)
    Set-Content -Path $fp.Path -Value $updated -NoNewline -Encoding UTF8
    Write-Host "Updated version in $($fp.Path)"
}

# 2. Build Release & create installer zip
powershell -ExecutionPolicy Bypass -File "$Root\scripts\build_release.ps1"
if ($LASTEXITCODE -ne 0) { throw "build_release.ps1 failed!" }

$ZipOut = "$Root\dist\CircleEmpiresMP_v${CleanVer}_Installer.zip"
if (-not (Test-Path $ZipOut)) { throw "Expected zip not found: $ZipOut" }

# 3. Commit & tag
Push-Location $Root
try {
    git add -A
    git commit -m "Release v$CleanVer"
    git tag -f "v$CleanVer"
    if (-not $SkipPush) {
        git push origin main --tags
        $gh = Get-Command gh -ErrorAction SilentlyContinue
        if ($gh) {
            gh release create "v$CleanVer" $ZipOut --repo $Repo --title "Circle Empires MP v$CleanVer" --generate-notes
        } else {
            Write-Host ""
            Write-Host "GitHub CLI (gh) nie jest zainstalowany."
            Write-Host "Utworz Release recznie tutaj: https://github.com/$Repo/releases/new?tag=v$CleanVer"
            Write-Host "I dolacz plik: $ZipOut"
        }
    }
} finally {
    Pop-Location
}
