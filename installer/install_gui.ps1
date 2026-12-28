param(
    [switch]$Silent,
    [ValidateSet("Install", "Uninstall", "")]
    [string]$Action = "",
    [ValidateSet("Install", "Uninstall", "")]
    [string]$InitialAction = "",
    [string]$GameDir = "",
    [switch]$AddFirewallRule,
    [string]$GitHubRepo = "Tukan0/CircleEmpiresMP",
    [string]$ReleaseApiUrl = "",
    [switch]$OfflineOnly
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$PayloadDir = Join-Path $ScriptDir "payload"
$ModVersion = "0.3.0-beta.1"
$FirewallRuleName = "Circle Empires MP Mod (TCP 25565)"
$FirewallDiscoveryRuleName = "Circle Empires MP Discovery (UDP 25566)"

Add-Type -AssemblyName System.IO.Compression.FileSystem
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

function Parse-SemVer([string]$v) {
    if ([string]::IsNullOrWhiteSpace($v)) { return $null }
    $clean = $v.Trim().TrimStart('v', 'V')
    $dash = $clean.IndexOfAny(@('-', '+', ' '))
    if ($dash -ge 0) { $clean = $clean.Substring(0, $dash) }
    $parts = $clean.Split('.')
    $major = 0; $minor = 0; $build = 0; $rev = 0
    if ($parts.Length -ge 1) { [void][int]::TryParse($parts[0], [ref]$major) }
    if ($parts.Length -ge 2) { [void][int]::TryParse($parts[1], [ref]$minor) }
    if ($parts.Length -ge 3) { [void][int]::TryParse($parts[2], [ref]$build) }
    if ($parts.Length -ge 4) { [void][int]::TryParse($parts[3], [ref]$rev) }
    return New-Object System.Version($major, $minor, $build, $rev)
}

function Get-InstalledModVersion([string]$dir) {
    if (-not (Test-ValidGameDir $dir)) { return "" }
    $dll = Join-Path $dir "BepInEx\plugins\CircleEmpiresMP\CircleEmpiresMP.Plugin.dll"
    if (-not (Test-Path $dll)) { return "" }
    try {
        $vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dll)
        if (-not [string]::IsNullOrWhiteSpace($vi.ProductVersion)) {
            $pv = $vi.ProductVersion.Split('+')[0]
            return $pv
        }
        if (-not [string]::IsNullOrWhiteSpace($vi.FileVersion)) {
            return $vi.FileVersion
        }
    } catch {}
    return "unknown"
}

function Get-LatestGitHubRelease([string]$repo, [string]$apiOverride) {
    $url = if (-not [string]::IsNullOrWhiteSpace($apiOverride)) {
        $apiOverride
    } else {
        "https://api.github.com/repos/$repo/releases/latest"
    }
    try {
        $headers = @{
            "User-Agent" = "CircleEmpiresMP-Installer/$ModVersion"
            "Accept"     = "application/vnd.github+json"
        }
        $rel = Invoke-RestMethod -Uri $url -Headers $headers -TimeoutSec 5 -ErrorAction Stop
        if ($null -eq $rel -or [string]::IsNullOrWhiteSpace($rel.tag_name)) { return $null }
        $ver = Parse-SemVer $rel.tag_name
        if ($null -eq $ver) { return $null }

        $zipAsset = $null
        if ($rel.assets) {
            foreach ($a in $rel.assets) {
                if ($a.name -like "*Installer*.zip") { $zipAsset = $a; break }
            }
            if ($null -eq $zipAsset) {
                foreach ($a in $rel.assets) {
                    if ($a.name -like "*.zip") { $zipAsset = $a; break }
                }
            }
        }
        if ($null -eq $zipAsset -or [string]::IsNullOrWhiteSpace($zipAsset.browser_download_url)) { return $null }

        return @{
            Tag         = [string]$rel.tag_name
            Version     = $ver
            DownloadUrl = [string]$zipAsset.browser_download_url
            AssetName   = [string]$zipAsset.name
            HtmlUrl     = [string]$rel.html_url
        }
    } catch {
        return $null
    }
}

function Download-ReleasePayload([string]$downloadUrl) {
    $tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("CircleEmpiresMP_upd_" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null
    $zipFile = Join-Path $tempRoot "release.zip"
    $extractDir = Join-Path $tempRoot "extracted"
    try {
        Invoke-WebRequest -Uri $downloadUrl -OutFile $zipFile -UseBasicParsing -TimeoutSec 20 -Headers @{ "User-Agent" = "CircleEmpiresMP-Installer/$ModVersion" }
        Expand-Archive -Path $zipFile -DestinationPath $extractDir -Force
        return @{
            TempRoot   = $tempRoot
            ExtractDir = $extractDir
        }
    } catch {
        Remove-Item -Path $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
        throw
    }
}

function Find-GameDirectory {
    $candidates = New-Object System.Collections.Generic.List[string]

    # 1. GOG Registry (product ID 1625340469)
    foreach ($regPath in @(
        "HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\1625340469",
        "HKLM:\SOFTWARE\GOG.com\Games\1625340469"
    )) {
        try {
            if (Test-Path $regPath) {
                $p = (Get-ItemProperty -Path $regPath -Name "path" -ErrorAction SilentlyContinue).path
                if ($p) { $candidates.Add($p) }
            }
        } catch {}
    }

    # 2. Steam Registry
    foreach ($regPath in @(
        "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam",
        "HKLM:\SOFTWARE\Valve\Steam"
    )) {
        try {
            if (Test-Path $regPath) {
                $sp = (Get-ItemProperty -Path $regPath -Name "InstallPath" -ErrorAction SilentlyContinue).InstallPath
                if ($sp) {
                    $candidates.Add((Join-Path $sp "steamapps\common\Circle Empires"))
                }
            }
        } catch {}
    }

    # 3. Common paths across standard Windows drives
    $relPaths = @(
        "GOG Games\Circle Empires",
        "GOG Galaxy\Games\Circle Empires",
        "Games\Circle Empires",
        "SteamLibrary\steamapps\common\Circle Empires"
    )
    $candidates.Add("C:\Program Files (x86)\GOG Galaxy\Games\Circle Empires")
    $candidates.Add("C:\Program Files\GOG Galaxy\Games\Circle Empires")
    $candidates.Add("C:\Program Files (x86)\Steam\steamapps\common\Circle Empires")
    foreach ($drv in @("C", "D", "E", "F", "G")) {
        foreach ($rel in $relPaths) {
            $candidates.Add("${drv}:\$rel")
        }
    }

    foreach ($dir in $candidates) {
        if (Test-ValidGameDir $dir) { return $dir }
    }
    return ""
}

function Test-ValidGameDir([string]$dir) {
    if ([string]::IsNullOrWhiteSpace($dir)) { return $false }
    if (-not (Test-Path $dir)) { return $false }
    $exe = Join-Path $dir "Circle Empires.exe"
    $dll = Join-Path $dir "Circle Empires_Data\Managed\Assembly-CSharp.dll"
    return (Test-Path $exe) -and (Test-Path $dll)
}

function Get-ModStatus([string]$dir) {
    if (-not (Test-ValidGameDir $dir)) { return "Invalid" }
    $hasBep = Test-Path (Join-Path $dir "BepInEx\core\BepInEx.dll")
    $hasPlugin = Test-Path (Join-Path $dir "BepInEx\plugins\CircleEmpiresMP\CircleEmpiresMP.Plugin.dll")
    $hasProto = Test-Path (Join-Path $dir "BepInEx\plugins\CircleEmpiresMP\CircleEmpiresMP.Protocol.dll")
    if ($hasBep -and $hasPlugin -and $hasProto) { return "Installed" }
    if ($hasBep) { return "BepInExOnly" }
    return "NotInstalled"
}

function Get-OriginalFileSet([string]$dir, [string]$backupPath) {
    $set = @{}
    if (Test-Path $backupPath) {
        foreach ($line in (Get-Content $backupPath)) {
            if ($line.Trim().Length -gt 0) {
                $rel = ($line -split "`t")[0].Replace('/', '\').ToLowerInvariant()
                $set[$rel] = $true
            }
        }
    }
    return $set
}

function Save-BackupIfMissing([string]$dir, [string]$backupPath) {
    if (Test-Path $backupPath) { return }
    $bepRoot = (Join-Path $dir "BepInEx").ToLowerInvariant()
    $modRootFiles = @("winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt")
    $files = Get-ChildItem -Path $dir -Recurse -File -Force | Sort-Object FullName
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($f in $files) {
        $fullLow = $f.FullName.ToLowerInvariant()
        if ($fullLow.StartsWith($bepRoot + "\") -or $fullLow -eq $bepRoot) { continue }
        $rel = $f.FullName.Substring($dir.Length).TrimStart('\')
        if ($modRootFiles -contains $rel.ToLowerInvariant()) { continue }
        $lines.Add(("{0}`t{1}`t{2:o}" -f $rel, $f.Length, $f.LastWriteTimeUtc))
    }
    $parent = Split-Path -Parent $backupPath
    if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    Set-Content -Path $backupPath -Value $lines -Encoding UTF8
}

function Install-Mod([string]$dir, [bool]$addFw, [bool]$checkGitHub) {
    if (-not (Test-ValidGameDir $dir)) {
        throw "Wybrany folder nie zawiera gry Circle Empires (brak Circle Empires.exe lub Assembly-CSharp.dll)."
    }

    $activePayloadDir = $PayloadDir
    $sourceLabel = "lokalnej paczki v$ModVersion"
    $tempCleanup = $null

    $bundledVer = Parse-SemVer $ModVersion
    $installedVerStr = Get-InstalledModVersion $dir
    $installedVer = Parse-SemVer $installedVerStr

    if ($checkGitHub -and (-not $OfflineOnly)) {
        $remote = Get-LatestGitHubRelease $GitHubRepo $ReleaseApiUrl
        if ($null -ne $remote) {
            $newerThanBundled = ($null -eq $bundledVer) -or ($remote.Version -gt $bundledVer)
            $newerThanInstalled = ($null -eq $installedVer) -or ($remote.Version -gt $installedVer)
            if ($newerThanBundled -and $newerThanInstalled) {
                $dl = Download-ReleasePayload $remote.DownloadUrl
                $tempCleanup = $dl.TempRoot
                $candidatePayload = Join-Path $dl.ExtractDir "payload"
                if (Test-Path (Join-Path $candidatePayload "CircleEmpiresMP.Plugin.dll")) {
                    $activePayloadDir = $candidatePayload
                    $sourceLabel = "GitHub ($($remote.Tag))"
                } elseif (Test-Path (Join-Path $dl.ExtractDir "CircleEmpiresMP.Plugin.dll")) {
                    $activePayloadDir = $dl.ExtractDir
                    $sourceLabel = "GitHub ($($remote.Tag))"
                } else {
                    Remove-Item -Path $tempCleanup -Recurse -Force -ErrorAction SilentlyContinue
                    $tempCleanup = $null
                    $sourceLabel = "lokalnej paczki v$ModVersion (pobrana paczka z GitHuba nie miala payload)"
                }
            } else {
                $sourceLabel = "lokalnej paczki v$ModVersion (brak nowszej wersji na GitHubie; ostatnia: $($remote.Tag))"
            }
        } else {
            $sourceLabel = "lokalnej paczki v$ModVersion (GitHub niedostepny lub brak wydan)"
        }
    }

    try {
        # Prefer BepInEx zip from active payload, fall back to bundled zip
        $bepZip = Get-ChildItem -Path $activePayloadDir -Filter "BepInEx_win_x86_*.zip" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -eq $bepZip) {
            $bepZip = Get-ChildItem -Path $PayloadDir -Filter "BepInEx_win_x86_*.zip" -ErrorAction SilentlyContinue | Select-Object -First 1
        }
        $bepCfg = Join-Path $activePayloadDir "BepInEx.cfg"
        if (-not (Test-Path $bepCfg)) { $bepCfg = Join-Path $PayloadDir "BepInEx.cfg" }

        $pluginDll = Join-Path $activePayloadDir "CircleEmpiresMP.Plugin.dll"
        $protoDll = Join-Path $activePayloadDir "CircleEmpiresMP.Protocol.dll"

        if ($null -eq $bepZip -or -not (Test-Path $bepCfg) -or -not (Test-Path $pluginDll) -or -not (Test-Path $protoDll)) {
            throw "Brak wymaganego pliku w paczce instalatora ($activePayloadDir)."
        }

        $backupPath = Join-Path $dir "BepInEx\CircleEmpiresMP_backup.txt"
        Save-BackupIfMissing $dir $backupPath
        $origSet = Get-OriginalFileSet $dir $backupPath

        # Verify BepInEx zip does not overwrite any original game file
        $zip = [System.IO.Compression.ZipFile]::OpenRead($bepZip.FullName)
        $conflicts = @()
        try {
            foreach ($entry in $zip.Entries) {
                if ([string]::IsNullOrEmpty($entry.Name)) { continue }
                $norm = $entry.FullName.Replace('/', '\').ToLowerInvariant()
                if ($origSet.ContainsKey($norm)) {
                    $conflicts += $entry.FullName
                }
            }
        } finally {
            $zip.Dispose()
        }
        if ($conflicts.Count -gt 0) {
            throw "Wykryto konflikt z oryginalnymi plikami gry: $($conflicts -join ', ')"
        }

        Expand-Archive -Path $bepZip.FullName -DestinationPath $dir -Force

        $cfgDir = Join-Path $dir "BepInEx\config"
        $plugDir = Join-Path $dir "BepInEx\plugins\CircleEmpiresMP"
        $logsDir = Join-Path $dir "BepInEx\logs"
        New-Item -ItemType Directory -Force -Path $cfgDir, $plugDir, $logsDir | Out-Null

        Copy-Item -Path $bepCfg -Destination (Join-Path $cfgDir "BepInEx.cfg") -Force
        Copy-Item -Path $pluginDll -Destination (Join-Path $plugDir "CircleEmpiresMP.Plugin.dll") -Force
        Copy-Item -Path $protoDll -Destination (Join-Path $plugDir "CircleEmpiresMP.Protocol.dll") -Force
    } finally {
        if ($null -ne $tempCleanup -and (Test-Path $tempCleanup)) {
            Remove-Item -Path $tempCleanup -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    $fwMsg = ""
    if ($addFw) {
        try {
            $cmd = "/c netsh advfirewall firewall delete rule name=`"$FirewallRuleName`" >nul 2>&1 & netsh advfirewall firewall delete rule name=`"$FirewallDiscoveryRuleName`" >nul 2>&1 & netsh advfirewall firewall add rule name=`"$FirewallRuleName`" dir=in action=allow protocol=TCP localport=25565 & netsh advfirewall firewall add rule name=`"$FirewallDiscoveryRuleName`" dir=in action=allow protocol=UDP localport=25566"
            $p = Start-Process -FilePath "cmd.exe" -ArgumentList $cmd -Verb RunAs -Wait -PassThru
            if ($p.ExitCode -eq 0) {
                $fwMsg = "`nDodano reguly zapory Windows dla portow TCP 25565 i UDP 25566."
            } else {
                $fwMsg = "`nNie udalo sie dodac reguly zapory (kod $($p.ExitCode))."
            }
        } catch {
            $fwMsg = "`nPominieto regule zapory Windows: $($_.Exception.Message)"
        }
    }

    return "Gotowe! Zainstalowano mod Circle Empires MP ze zrodla: $sourceLabel.`n`nUruchom gre normalnie — lobby MP otworzysz w Menu Glownym lub klawiszem F8.$fwMsg"
}

function Uninstall-Mod([string]$dir) {
    if (-not (Test-ValidGameDir $dir)) {
        throw "Wybrany folder nie zawiera gry Circle Empires."
    }

    $backupPath = Join-Path $dir "BepInEx\CircleEmpiresMP_backup.txt"
    $origSet = Get-OriginalFileSet $dir $backupPath

    $modRoots = @(
        "BepInEx",
        "winhttp.dll",
        "doorstop_config.ini",
        ".doorstop_version",
        "changelog.txt"
    )

    foreach ($item in $modRoots) {
        $full = Join-Path $dir $item
        if (-not (Test-Path $full)) { continue }
        $obj = Get-Item -Force $full
        if ($obj.PSIsContainer) {
            foreach ($f in (Get-ChildItem -Path $full -Recurse -File -Force)) {
                $rel = $f.FullName.Substring($dir.Length).TrimStart('\').ToLowerInvariant()
                if ($origSet.ContainsKey($rel)) {
                    throw "PRZERWANO: Znaleziono oryginalny plik gry w $item : $rel"
                }
            }
        } else {
            $rel = $full.Substring($dir.Length).TrimStart('\').ToLowerInvariant()
            if ($origSet.ContainsKey($rel)) {
                throw "PRZERWANO: Odmowa usuniecia oryginalnego pliku gry: $rel"
            }
        }
    }

    $removed = 0
    foreach ($item in $modRoots) {
        $full = Join-Path $dir $item
        if (-not (Test-Path $full)) { continue }
        $obj = Get-Item -Force $full
        if ($obj.PSIsContainer) {
            $cnt = (Get-ChildItem -Path $full -Recurse -File -Force).Count
            Remove-Item -Path $full -Recurse -Force
            $removed += $cnt
        } else {
            Remove-Item -Path $full -Force
            $removed++
        }
    }

    try {
        $fwDelCmd = "/c netsh advfirewall firewall delete rule name=`"$FirewallRuleName`" >nul 2>&1 & netsh advfirewall firewall delete rule name=`"$FirewallDiscoveryRuleName`" >nul 2>&1"
        Start-Process -FilePath "cmd.exe" -ArgumentList $fwDelCmd -WindowStyle Hidden -Wait | Out-Null
    } catch {}

    return "Odinstalowano pomyslnie ($removed plikow BepInEx/moda). Oryginalne pliki gry pozostaly nietkniete."
}

# ==================== SILENT CLI MODE ====================
if ($Silent) {
    if ([string]::IsNullOrWhiteSpace($GameDir)) {
        $GameDir = Find-GameDirectory
    }
    if ($Action -eq "Install") {
        $msg = Install-Mod $GameDir ([bool]$AddFirewallRule) (-not [bool]$OfflineOnly)
        Write-Output $msg
        exit 0
    } elseif ($Action -eq "Uninstall") {
        $msg = Uninstall-Mod $GameDir
        Write-Output $msg
        exit 0
    } else {
        throw "W trybie -Silent podaj -Action Install lub -Action Uninstall."
    }
}

# ==================== WINFORMS GUI MODE ====================
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$form = New-Object System.Windows.Forms.Form
$form.Text = "Circle Empires Multiplayer Mod v$ModVersion - Instalator"
$form.Size = New-Object System.Drawing.Size(560, 378)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9)

$lblTitle = New-Object System.Windows.Forms.Label
$lblTitle.Text = "Circle Empires Multiplayer Mod v$ModVersion"
$lblTitle.Font = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
$lblTitle.Location = New-Object System.Drawing.Point(18, 14)
$lblTitle.Size = New-Object System.Drawing.Size(510, 28)
$form.Controls.Add($lblTitle)

$lblSub = New-Object System.Windows.Forms.Label
$lblSub.Text = "Archon Co-op  |  Osobne Imperia PvP (1v1)  |  Osobne Imperia Sojusz (Co-op)"
$lblSub.ForeColor = [System.Drawing.Color]::DimGray
$lblSub.Location = New-Object System.Drawing.Point(19, 42)
$lblSub.Size = New-Object System.Drawing.Size(510, 20)
$form.Controls.Add($lblSub)

$lblDir = New-Object System.Windows.Forms.Label
$lblDir.Text = "Folder gry Circle Empires:"
$lblDir.Location = New-Object System.Drawing.Point(18, 72)
$lblDir.Size = New-Object System.Drawing.Size(300, 18)
$form.Controls.Add($lblDir)

$txtDir = New-Object System.Windows.Forms.TextBox
$txtDir.Location = New-Object System.Drawing.Point(18, 94)
$txtDir.Size = New-Object System.Drawing.Size(412, 24)
$form.Controls.Add($txtDir)

$btnBrowse = New-Object System.Windows.Forms.Button
$btnBrowse.Text = "Przegladaj..."
$btnBrowse.Location = New-Object System.Drawing.Point(438, 92)
$btnBrowse.Size = New-Object System.Drawing.Size(92, 27)
$form.Controls.Add($btnBrowse)

$lblStatus = New-Object System.Windows.Forms.Label
$lblStatus.Location = New-Object System.Drawing.Point(18, 126)
$lblStatus.Size = New-Object System.Drawing.Size(512, 34)
$form.Controls.Add($lblStatus)

$lblUpdate = New-Object System.Windows.Forms.Label
$lblUpdate.Text = "Wersja w paczce: v$ModVersion | GitHub: $GitHubRepo (nie sprawdzono)"
$lblUpdate.ForeColor = [System.Drawing.Color]::DimGray
$lblUpdate.Location = New-Object System.Drawing.Point(18, 166)
$lblUpdate.Size = New-Object System.Drawing.Size(375, 22)
$form.Controls.Add($lblUpdate)

$btnCheckUpd = New-Object System.Windows.Forms.Button
$btnCheckUpd.Text = "Sprawdz GitHub"
$btnCheckUpd.Location = New-Object System.Drawing.Point(400, 162)
$btnCheckUpd.Size = New-Object System.Drawing.Size(130, 26)
$form.Controls.Add($btnCheckUpd)

$chkGitHub = New-Object System.Windows.Forms.CheckBox
$chkGitHub.Text = "Pobierz nowsza wersje z GitHuba ($GitHubRepo), jesli dostepna"
$chkGitHub.Location = New-Object System.Drawing.Point(18, 198)
$chkGitHub.Size = New-Object System.Drawing.Size(512, 22)
$chkGitHub.Checked = -not [bool]$OfflineOnly
$form.Controls.Add($chkGitHub)

$chkFirewall = New-Object System.Windows.Forms.CheckBox
$chkFirewall.Text = "Utworz reguly zapory Windows: TCP 25565 + UDP 25566 (wykrywanie gier, wymaga admina)"
$chkFirewall.Location = New-Object System.Drawing.Point(18, 224)
$chkFirewall.Size = New-Object System.Drawing.Size(512, 22)
$chkFirewall.Checked = $false
$form.Controls.Add($chkFirewall)

$btnInstall = New-Object System.Windows.Forms.Button
$btnInstall.Text = "Zainstaluj / Aktualizuj mod"
$btnInstall.Font = New-Object System.Drawing.Font("Segoe UI", 9, [System.Drawing.FontStyle]::Bold)
$btnInstall.Location = New-Object System.Drawing.Point(18, 262)
$btnInstall.Size = New-Object System.Drawing.Size(220, 40)
$form.Controls.Add($btnInstall)

$btnUninstall = New-Object System.Windows.Forms.Button
$btnUninstall.Text = "Odinstaluj mod"
$btnUninstall.Location = New-Object System.Drawing.Point(250, 262)
$btnUninstall.Size = New-Object System.Drawing.Size(155, 40)
$form.Controls.Add($btnUninstall)

$btnClose = New-Object System.Windows.Forms.Button
$btnClose.Text = "Zamknij"
$btnClose.Location = New-Object System.Drawing.Point(417, 262)
$btnClose.Size = New-Object System.Drawing.Size(113, 40)
$form.Controls.Add($btnClose)

$lblHint = New-Object System.Windows.Forms.Label
$lblHint.Text = "Przy braku internetu instalator uzyje lokalnej paczki v$ModVersion. Oryginalne pliki gry sa bezpieczne."
$lblHint.ForeColor = [System.Drawing.Color]::Gray
$lblHint.Location = New-Object System.Drawing.Point(18, 312)
$lblHint.Size = New-Object System.Drawing.Size(512, 18)
$form.Controls.Add($lblHint)

function Update-UiStatus {
    $d = $txtDir.Text.Trim()
    $st = Get-ModStatus $d
    $iv = Get-InstalledModVersion $d
    $ivLabel = if ([string]::IsNullOrWhiteSpace($iv)) { "" } else { " (zainstalowana: v$iv)" }
    switch ($st) {
        "Installed" {
            $lblStatus.Text = "Status: Mod Circle Empires MP jest ZAINSTALOWANY$ivLabel. Mozesz zaktualizowac lub odinstalowac."
            $lblStatus.ForeColor = [System.Drawing.Color]::DarkGreen
            $btnInstall.Enabled = $true
            $btnUninstall.Enabled = $true
        }
        "BepInExOnly" {
            $lblStatus.Text = "Status: Wykryto gre i BepInEx (bez pluginu MP). Gotowy do instalacji."
            $lblStatus.ForeColor = [System.Drawing.Color]::DarkBlue
            $btnInstall.Enabled = $true
            $btnUninstall.Enabled = $true
        }
        "NotInstalled" {
            $lblStatus.Text = "Status: Wykryto czysta instalacje Circle Empires. Gotowy do instalacji moda."
            $lblStatus.ForeColor = [System.Drawing.Color]::DarkBlue
            $btnInstall.Enabled = $true
            $btnUninstall.Enabled = $false
        }
        default {
            $lblStatus.Text = "Status: Nie znaleziono Circle Empires.exe w tym folderze. Kliknij 'Przegladaj...'."
            $lblStatus.ForeColor = [System.Drawing.Color]::Firebrick
            $btnInstall.Enabled = $false
            $btnUninstall.Enabled = $false
        }
    }
}

$txtDir.Add_TextChanged({ Update-UiStatus })

$btnBrowse.Add_Click({
    $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
    $dlg.Description = "Wybierz glowny folder gry Circle Empires (gdzie znajduje sie Circle Empires.exe)"
    if (Test-Path $txtDir.Text) { $dlg.SelectedPath = $txtDir.Text }
    if ($dlg.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) {
        $txtDir.Text = $dlg.SelectedPath
    }
})

$btnCheckUpd.Add_Click({
    $form.Cursor = [System.Windows.Forms.Cursors]::WaitCursor
    $lblUpdate.Text = "Sprawdzam GitHub ($GitHubRepo)..."
    $form.Refresh()
    try {
        $remote = Get-LatestGitHubRelease $GitHubRepo $ReleaseApiUrl
        if ($null -eq $remote) {
            $lblUpdate.Text = "W paczce: v$ModVersion | GitHub: niedostepny lub brak wydan"
            $lblUpdate.ForeColor = [System.Drawing.Color]::DarkOrange
        } else {
            $bv = Parse-SemVer $ModVersion
            if ($remote.Version -gt $bv) {
                $lblUpdate.Text = "Dostepna NOWA wersja na GitHubie: $($remote.Tag) (paczka: v$ModVersion)"
                $lblUpdate.ForeColor = [System.Drawing.Color]::DarkGreen
            } else {
                $lblUpdate.Text = "Masz aktualna wersje: v$ModVersion (GitHub: $($remote.Tag))"
                $lblUpdate.ForeColor = [System.Drawing.Color]::DarkBlue
            }
        }
    } finally {
        $form.Cursor = [System.Windows.Forms.Cursors]::Default
    }
})

$btnInstall.Add_Click({
    try {
        $form.Cursor = [System.Windows.Forms.Cursors]::WaitCursor
        $msg = Install-Mod $txtDir.Text.Trim() $chkFirewall.Checked $chkGitHub.Checked
        Update-UiStatus
        [System.Windows.Forms.MessageBox]::Show($msg, "Instalacja zakonczona", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
    } catch {
        [System.Windows.Forms.MessageBox]::Show("Blad instalacji:`n`n$($_.Exception.Message)", "Blad", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    } finally {
        $form.Cursor = [System.Windows.Forms.Cursors]::Default
    }
})

$btnUninstall.Add_Click({
    $res = [System.Windows.Forms.MessageBox]::Show(
        "Czy na pewno chcesz odinstalowac mod Circle Empires MP (oraz BepInEx) z folderu:`n$($txtDir.Text.Trim())`n`nOryginalne pliki gry pozostana nietkniete.",
        "Potwierdzenie deinstalacji",
        [System.Windows.Forms.MessageBoxButtons]::YesNo,
        [System.Windows.Forms.MessageBoxIcon]::Question
    )
    if ($res -ne [System.Windows.Forms.DialogResult]::Yes) { return }
    try {
        $form.Cursor = [System.Windows.Forms.Cursors]::WaitCursor
        $msg = Uninstall-Mod $txtDir.Text.Trim()
        Update-UiStatus
        [System.Windows.Forms.MessageBox]::Show($msg, "Deinstalacja zakonczona", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
    } catch {
        [System.Windows.Forms.MessageBox]::Show("Blad deinstalacji:`n`n$($_.Exception.Message)", "Blad", [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    } finally {
        $form.Cursor = [System.Windows.Forms.Cursors]::Default
    }
})

$btnClose.Add_Click({ $form.Close() })

if (-not [string]::IsNullOrWhiteSpace($GameDir)) {
    $txtDir.Text = $GameDir
} else {
    $txtDir.Text = Find-GameDirectory
}
Update-UiStatus

if ($InitialAction -eq "Uninstall" -and $btnUninstall.Enabled) {
    $form.ActiveControl = $btnUninstall
} else {
    $form.ActiveControl = $btnInstall
}

[void]$form.ShowDialog()
