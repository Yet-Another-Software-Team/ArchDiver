<#
.SYNOPSIS
    Installs or uninstalls ArchDiver (GUI and/or CLI) on Windows without cloning the repository.
.DESCRIPTION
    Downloads prebuilt ArchDiver release archives from GitHub Releases (or a local directory via -LocalArchiveDir),
    verifies SHA-256 checksums when available, installs into %LOCALAPPDATA%\Programs\ArchDiver, configures User PATH
    for the CLI, and creates a Start Menu shortcut for the Desktop GUI.
.EXAMPLE
    irm https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.ps1 | iex
.EXAMPLE
    & ([scriptblock]::Create((irm https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.ps1))) -Component cli
.EXAMPLE
    .\installer\install.ps1 -Uninstall
#>
[CmdletBinding()]
param(
    [ValidateSet("all", "cli", "gui")]
    [string]$Component = "all",
    [string]$Version = "latest",
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\ArchDiver"),
    [string]$Repo = "Yet-Another-Software-Team/ArchDiver",
    [string]$LocalArchiveDir = "",
    [switch]$NoPath,
    [switch]$NoShortcut,
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"

$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\ArchDiver"
$shortcutPath = Join-Path $startMenuDir "ArchDiver.lnk"

function Remove-FromUserPath([string]$DirToRemove) {
    $current = [Environment]::GetEnvironmentVariable("Path", "User")
    if ([string]::IsNullOrWhiteSpace($current)) { return }
    $normalizedTarget = $DirToRemove.TrimEnd('\').ToLowerInvariant()
    $entries = @($current -split ';' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    $kept = @($entries | Where-Object { $_.TrimEnd('\').ToLowerInvariant() -ne $normalizedTarget })
    if ($kept.Count -ne $entries.Count) {
        [Environment]::SetEnvironmentVariable("Path", ($kept -join ';'), "User")
    }
}

function Add-ToUserPath([string]$DirToAdd) {
    $current = [Environment]::GetEnvironmentVariable("Path", "User")
    $normalizedTarget = $DirToAdd.TrimEnd('\').ToLowerInvariant()
    $entries = @()
    if (-not [string]::IsNullOrWhiteSpace($current)) {
        $entries = $current -split ';' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    }
    $exists = $entries | Where-Object { $_.TrimEnd('\').ToLowerInvariant() -eq $normalizedTarget }
    if (-not $exists) {
        $newPath = ($entries + $DirToAdd) -join ';'
        [Environment]::SetEnvironmentVariable("Path", $newPath, "User")
    }
    if (($env:Path -split ';' | Where-Object { $_.TrimEnd('\').ToLowerInvariant() -eq $normalizedTarget }).Count -eq 0) {
        $env:Path = "$env:Path;$DirToAdd"
    }
}

if ($Uninstall) {
    Write-Host "Uninstalling ArchDiver from $InstallDir..." -ForegroundColor Cyan
    if (-not $NoPath) {
        Remove-FromUserPath $InstallDir
    }
    if ((-not $NoShortcut) -and (Test-Path $startMenuDir)) {
        Remove-Item -Recurse -Force $startMenuDir
        Write-Host "  Removed Start Menu shortcut."
    }
    if (Test-Path $InstallDir) {
        Remove-Item -Recurse -Force $InstallDir
        Write-Host "  Removed installation directory."
    }
    Write-Host "ArchDiver uninstalled successfully." -ForegroundColor Green
    return
}

# Detect Windows architecture
$arch = $env:PROCESSOR_ARCHITECTURE
if ($env:PROCESSOR_ARCHITEW6432) { $arch = $env:PROCESSOR_ARCHITEW6432 }
$rid = switch -Regex ($arch) {
    "ARM64" { "win-arm64" }
    default { "win-x64" }
}

$assetPrefix = switch ($Component) {
    "cli" { "archdiver-cli" }
    "gui" { "archdiver-gui" }
    default { "archdiver-bundle" }
}

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("archdiver-install-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null

try {
    $zipPath = ""
    $expectedHash = $null
    $resolvedVersion = $Version

    if (-not [string]::IsNullOrWhiteSpace($LocalArchiveDir)) {
        $localRoot = (Resolve-Path $LocalArchiveDir).Path
        $matched = Get-ChildItem -Path $localRoot -Filter "$assetPrefix-*-$rid.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $matched) {
            throw "Could not find '$assetPrefix-*-$rid.zip' in '$localRoot'."
        }
        $zipPath = $matched.FullName
        $checksumCandidates = Get-ChildItem -Path $localRoot -Filter "checksums*.txt" -ErrorAction SilentlyContinue
        foreach ($cf in $checksumCandidates) {
            $line = Get-Content $cf.FullName | Where-Object { $_ -match ([regex]::Escape($matched.Name) + '$') } | Select-Object -First 1
            if ($line) { $expectedHash = ($line -split '\s+')[0].ToLowerInvariant(); break }
        }
        Write-Host "Installing ArchDiver ($Component, $rid) from local archive: $($matched.Name)" -ForegroundColor Cyan
    } else {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $headers = @{ "User-Agent" = "ArchDiver-Installer" }
        $apiUrl = if ($Version -eq "latest") {
            "https://api.github.com/repos/$Repo/releases/latest"
        } else {
            $tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
            "https://api.github.com/repos/$Repo/releases/tags/$tag"
        }

        Write-Host "Fetching release metadata from $Repo ($Version)..." -ForegroundColor Cyan
        $release = Invoke-RestMethod -Uri $apiUrl -Headers $headers
        $resolvedVersion = $release.tag_name
        $cleanTag = $resolvedVersion.TrimStart('v', 'V')
        $assetName = "$assetPrefix-$cleanTag-$rid.zip"

        $asset = $release.assets | Where-Object { $_.name -eq $assetName } | Select-Object -First 1
        if (-not $asset) {
            throw "Release $resolvedVersion does not contain asset '$assetName'."
        }

        $zipPath = Join-Path $tempDir $assetName
        Write-Host "Downloading $assetName ($resolvedVersion)..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zipPath -Headers $headers -UseBasicParsing

        $checksumAsset = $release.assets | Where-Object { $_.name -eq "checksums.txt" -or $_.name -eq "checksums-$rid.txt" } | Select-Object -First 1
        if ($checksumAsset) {
            $checksumPath = Join-Path $tempDir $checksumAsset.name
            Invoke-WebRequest -Uri $checksumAsset.browser_download_url -OutFile $checksumPath -Headers $headers -UseBasicParsing
            $line = Get-Content $checksumPath | Where-Object { $_ -match ([regex]::Escape($assetName) + '$') } | Select-Object -First 1
            if ($line) { $expectedHash = ($line -split '\s+')[0].ToLowerInvariant() }
        }
    }

    if ($expectedHash) {
        Write-Host "Verifying SHA-256 checksum..." -ForegroundColor Cyan
        $actualHash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $expectedHash) {
            throw "SHA-256 checksum mismatch! Expected $expectedHash, got $actualHash."
        }
        Write-Host "  Checksum verified." -ForegroundColor Green
    }

    Write-Host "Extracting to $InstallDir..." -ForegroundColor Cyan
    if (Test-Path $InstallDir) {
        Remove-Item -Recurse -Force $InstallDir
    }
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $InstallDir)

    if (($Component -eq "all" -or $Component -eq "cli") -and (-not $NoPath)) {
        Add-ToUserPath $InstallDir
        Write-Host "  Added '$InstallDir' to User PATH." -ForegroundColor Green
    }

    if (($Component -eq "all" -or $Component -eq "gui") -and (-not $NoShortcut)) {
        $guiExe = Join-Path $InstallDir "ArchDiver.GUI.exe"
        if (Test-Path $guiExe) {
            New-Item -ItemType Directory -Force -Path $startMenuDir | Out-Null
            $wsh = New-Object -ComObject WScript.Shell
            $sc = $wsh.CreateShortcut($shortcutPath)
            $sc.TargetPath = $guiExe
            $sc.WorkingDirectory = $InstallDir
            $sc.Description = "ArchDiver - Architecture Graph & Smells Explorer"
            $sc.IconLocation = "$guiExe,0"
            $sc.Save()
            Write-Host "  Created Start Menu shortcut: $shortcutPath" -ForegroundColor Green
        }
    }

    Write-Host "`nArchDiver ($Component) installed successfully to $InstallDir!" -ForegroundColor Green
    if ($Component -eq "all" -or $Component -eq "cli") {
        Write-Host "  Run 'archdiver --version' in a new terminal to verify the CLI."
    }
    if ($Component -eq "all" -or $Component -eq "gui") {
        Write-Host "  Launch 'ArchDiver' from the Start Menu or run: `"$InstallDir\ArchDiver.GUI.exe`""
    }
}
finally {
    if (Test-Path $tempDir) { Remove-Item -Recurse -Force $tempDir -ErrorAction SilentlyContinue }
}
