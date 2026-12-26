param(
    [string]$GameDir = "F:\GOG Galaxy\Games\Circle Empires",
    [string]$BackupList = "d:\AI\CircleEmpiresMP\game_files_backup.txt",
    [switch]$WhatIf
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $GameDir)) {
    throw "Game directory not found: $GameDir"
}
if (-not (Test-Path $BackupList)) {
    throw "Backup inventory file not found: $BackupList"
}

$originalFiles = @{}
foreach ($line in (Get-Content $BackupList)) {
    if ($line.Trim().Length -gt 0) {
        $rel = ($line -split "`t")[0].Replace('/', '\').ToLowerInvariant()
        $originalFiles[$rel] = $true
    }
}

$modRoots = @(
    "BepInEx",
    "winhttp.dll",
    "doorstop_config.ini",
    ".doorstop_version",
    "changelog.txt"
)

Write-Host "=== Circle Empires MP Mod Uninstaller ==="
Write-Host "GameDir : $GameDir"
Write-Host "Backup  : $BackupList ($($originalFiles.Count) original files protected)"
Write-Host "Mode    : $(if ($WhatIf) { 'DRY-RUN (-WhatIf)' } else { 'LIVE DELETE' })"
Write-Host ""

$removedCount = 0
foreach ($item in $modRoots) {
    $fullPath = Join-Path $GameDir $item
    if (-not (Test-Path $fullPath)) { continue }

    $obj = Get-Item -Force $fullPath
    if ($obj.PSIsContainer) {
        # Verify NO original game file exists inside this folder
        $innerFiles = Get-ChildItem -Path $fullPath -Recurse -File -Force
        foreach ($f in $innerFiles) {
            $rel = $f.FullName.Substring($GameDir.Length).TrimStart('\').ToLowerInvariant()
            if ($originalFiles.ContainsKey($rel)) {
                throw "ABORTING: Original game file detected inside $item : $rel"
            }
        }
        if ($WhatIf) {
            Write-Host "[WhatIf] Would remove folder: $fullPath ($($innerFiles.Count) files)"
        } else {
            Remove-Item -Path $fullPath -Recurse -Force
            Write-Host "Removed folder: $fullPath"
        }
        $removedCount += $innerFiles.Count
    } else {
        $rel = $fullPath.Substring($GameDir.Length).TrimStart('\').ToLowerInvariant()
        if ($originalFiles.ContainsKey($rel)) {
            throw "ABORTING: Refusing to delete original game file: $rel"
        }
        if ($WhatIf) {
            Write-Host "[WhatIf] Would remove file  : $fullPath"
        } else {
            Remove-Item -Path $fullPath -Force
            Write-Host "Removed file  : $fullPath"
        }
        $removedCount++
    }
}

Write-Host ""
if ($WhatIf) {
    Write-Host "Dry-run complete. $removedCount mod file(s) would be removed. Original game files untouched."
} else {
    Write-Host "Uninstall complete. Removed $removedCount mod file(s). Original game files intact."
}
