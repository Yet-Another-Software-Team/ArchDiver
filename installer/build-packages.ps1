<#
.SYNOPSIS
    Builds ArchDiver Windows release archives (.zip) and WiX MSI installer (.msi).
.EXAMPLE
    .\installer\build-packages.ps1 -Version 0.1.0 -Rid win-x64
#>
[CmdletBinding()]
param(
    [string]$Version = "0.1.0",
    [ValidateSet("win-x64", "win-arm64")]
    [string]$Rid = "win-x64",
    [string]$OutputDir = "artifacts\dist",
    [switch]$SkipMsi
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$cleanVersion = $Version.TrimStart('v', 'V')
# MSI requires numeric Major.Minor.Build (strip any -prerelease/+metadata suffix)
$msiVersion = ($cleanVersion -split '[-+]')[0]
if ($msiVersion -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
    throw "Invalid numeric version for MSI: '$msiVersion' (derived from '$Version'). Expected Major.Minor.Patch."
}

$wixPlatform = if ($Rid -eq "win-arm64") { "arm64" } else { "x64" }

$stageRoot = Join-Path $repoRoot "artifacts\stage\$Rid"
$cliRaw = Join-Path $stageRoot "cli-raw"
$guiRaw = Join-Path $stageRoot "gui-raw"
$bundleDir = Join-Path $stageRoot "bundle"
$msiStage = Join-Path $repoRoot "artifacts\msi-stage\$Rid"
$distDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir } else { Join-Path $repoRoot $OutputDir }

foreach ($dir in @($stageRoot, $msiStage)) {
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
}
New-Item -ItemType Directory -Force -Path $cliRaw, $guiRaw, $bundleDir, $distDir | Out-Null

function Remove-NonRuntimeFiles([string]$TargetDir) {
    Get-ChildItem -Path $TargetDir -Recurse -File | Where-Object {
        $_.Extension -in @('.pdb', '.lib', '.xml', '.exp', '.a')
    } | Remove-Item -Force
}

Write-Host "==> Publishing ArchDiver CLI ($Rid, v$cleanVersion)..." -ForegroundColor Cyan
dotnet publish (Join-Path $repoRoot "src\ArchDiver.Cli\ArchDiver.Cli.csproj") `
    -c Release `
    -r $Rid `
    --self-contained true `
    -p:Version=$cleanVersion `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $cliRaw
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for ArchDiver.Cli" }
Remove-NonRuntimeFiles $cliRaw

Write-Host "==> Publishing ArchDiver GUI ($Rid, v$cleanVersion)..." -ForegroundColor Cyan
dotnet publish (Join-Path $repoRoot "src\ArchDiver.GUI\ArchDiver.GUI.csproj") `
    -c Release `
    -r $Rid `
    --self-contained true `
    -p:Version=$cleanVersion `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $guiRaw
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for ArchDiver.GUI" }
Remove-NonRuntimeFiles $guiRaw

Write-Host "==> Staging shared/GUI/CLI bundle..." -ForegroundColor Cyan
$msiShared = Join-Path $msiStage "shared"
$msiGui = Join-Path $msiStage "gui"
$msiCli = Join-Path $msiStage "cli"
New-Item -ItemType Directory -Force -Path $msiShared, $msiGui, $msiCli | Out-Null

$cliFiles = @{}
foreach ($f in Get-ChildItem -Path $cliRaw -Recurse -File) {
    $rel = $f.FullName.Substring($cliRaw.Length + 1)
    $cliFiles[$rel.ToLowerInvariant()] = @{ Rel = $rel; Full = $f.FullName }
}

$guiFiles = @{}
foreach ($f in Get-ChildItem -Path $guiRaw -Recurse -File) {
    $rel = $f.FullName.Substring($guiRaw.Length + 1)
    $guiFiles[$rel.ToLowerInvariant()] = @{ Rel = $rel; Full = $f.FullName }
}

function Copy-RelativeFile([string]$SourceFull, [string]$DestRoot, [string]$RelPath) {
    $destFull = Join-Path $DestRoot $RelPath
    $parent = Split-Path -Parent $destFull
    if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    Copy-Item -Path $SourceFull -Destination $destFull -Force
}

$sharedCount = 0; $guiOnlyCount = 0; $cliOnlyCount = 0

foreach ($key in $guiFiles.Keys) {
    $entry = $guiFiles[$key]
    Copy-RelativeFile $entry.Full $bundleDir $entry.Rel
    if ($cliFiles.ContainsKey($key)) {
        Copy-RelativeFile $entry.Full $msiShared $entry.Rel
        $sharedCount++
    } else {
        Copy-RelativeFile $entry.Full $msiGui $entry.Rel
        $guiOnlyCount++
    }
}

foreach ($key in $cliFiles.Keys) {
    if (-not $guiFiles.ContainsKey($key)) {
        $entry = $cliFiles[$key]
        Copy-RelativeFile $entry.Full $bundleDir $entry.Rel
        Copy-RelativeFile $entry.Full $msiCli $entry.Rel
        $cliOnlyCount++
    }
}

Write-Host "    Partitioned files -> shared: $sharedCount, gui-only: $guiOnlyCount, cli-only: $cliOnlyCount"

Write-Host "==> Creating ZIP archives..." -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression.FileSystem
function New-ZipFromDir([string]$SourceDir, [string]$ZipPath) {
    if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($SourceDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
}

$cliZip = Join-Path $distDir "archdiver-cli-$cleanVersion-$Rid.zip"
$guiZip = Join-Path $distDir "archdiver-gui-$cleanVersion-$Rid.zip"
$bundleZip = Join-Path $distDir "archdiver-bundle-$cleanVersion-$Rid.zip"

New-ZipFromDir $cliRaw $cliZip
New-ZipFromDir $guiRaw $guiZip
New-ZipFromDir $bundleDir $bundleZip

$produced = @($cliZip, $guiZip, $bundleZip)

if (-not $SkipMsi) {
    Write-Host "==> Building Windows MSI installer (WiX SDK, $wixPlatform, v$msiVersion)..." -ForegroundColor Cyan
    $wixProj = Join-Path $repoRoot "installer\windows\ArchDiver.Installer.wixproj"
    dotnet build $wixProj `
        -c Release `
        -p:InstallerVersion=$msiVersion `
        -p:InstallerPlatform=$wixPlatform `
        -p:StageDir=$msiStage
    if ($LASTEXITCODE -ne 0) { throw "WiX MSI build failed" }

    $msiBuilt = Get-ChildItem -Path (Join-Path $repoRoot "installer\windows\bin") -Recurse -Filter "ArchDiver-$msiVersion-win-$wixPlatform.msi" |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $msiBuilt) {
        throw "Expected MSI output not found under installer\windows\bin"
    }

    $msiDest = Join-Path $distDir "ArchDiver-$cleanVersion-$Rid.msi"
    Copy-Item -Path $msiBuilt.FullName -Destination $msiDest -Force
    $produced += $msiDest
}

Write-Host "==> Writing SHA-256 checksums..." -ForegroundColor Cyan
$checksumFile = Join-Path $distDir "checksums-$Rid.txt"
$lines = foreach ($file in $produced) {
    $hash = (Get-FileHash -Path $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path -Leaf $file)"
}
$lines | Set-Content -Path $checksumFile -Encoding ascii

Write-Host "`nArtifacts created in ${distDir}:" -ForegroundColor Green
foreach ($file in ($produced + $checksumFile)) {
    $sizeMb = [Math]::Round((Get-Item $file).Length / 1MB, 2)
    Write-Host ("  - {0} ({1} MB)" -f (Split-Path -Leaf $file), $sizeMb)
}
