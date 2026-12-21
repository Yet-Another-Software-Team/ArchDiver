# ArchDiver Installers & Release Packaging

This directory contains the native installers, one-liner command-line install scripts, and cross-platform packaging scripts for **ArchDiver** (Desktop GUI & CLI).

## Directory Layout

- `windows/ArchDiver.Installer.wixproj` & `windows/Package.wxs` — WiX SDK (`.msi`) installer project for Windows (`x64` / `arm64`) with selectable **Desktop GUI** and **CLI** features sharing a single `.NET 10` runtime payload.
- `linux/archdiver.desktop` — Freedesktop `.desktop` launcher template used for `.deb` packages.
- `macos/Info.plist.template` — macOS `.app` bundle metadata template used when building `.dmg` installers.
- `assets/` — Application icons (`archdiver.ico`, `archdiver.png`, `archdiver.svg`) and `LICENSE.rtf` for the Windows MSI license dialog.
- `build-packages.ps1` — Builds Windows `.zip` archives (`cli`, `gui`, `bundle`), the `.msi` installer, and SHA-256 checksums.
- `build-packages.sh` — Builds Linux (`.tar.gz`, `.deb`) and macOS (`.tar.gz`, `.dmg`) packages and SHA-256 checksums.
- `install.ps1` — Windows one-liner installer (installs into `%LOCALAPPDATA%\Programs\ArchDiver`, updates User `PATH`, creates Start Menu shortcut).
- `install.sh` — Linux & macOS one-liner installer (installs into `~/.local/lib/archdiver`, symlinks into `~/.local/bin`, creates desktop/app launcher).

## Building Packages Locally

### Windows (`.zip` + `.msi`)

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (WiX SDK packages restore automatically via NuGet):

```powershell
.\installer\build-packages.ps1 -Version 0.1.0 -Rid win-x64
```

Outputs are written to `artifacts\dist\`:
- `ArchDiver-0.1.0-win-x64.msi` — Interactive MSI installer with feature selection (Desktop GUI, Desktop Shortcut, CLI, System PATH).
- `archdiver-bundle-0.1.0-win-x64.zip` — Combined GUI + CLI portable bundle (shared runtime).
- `archdiver-cli-0.1.0-win-x64.zip` — Standalone CLI portable archive.
- `archdiver-gui-0.1.0-win-x64.zip` — Standalone Desktop GUI portable archive.
- `checksums-win-x64.txt` — SHA-256 checksums.

### Testing `install.ps1` Offline Against Local Builds

```powershell
.\installer\install.ps1 -Component all -LocalArchiveDir artifacts\dist -InstallDir "$env:TEMP\archdiver-test" -NoPath -NoShortcut
& "$env:TEMP\archdiver-test\archdiver.exe" --version
.\installer\install.ps1 -Uninstall -InstallDir "$env:TEMP\archdiver-test"
```

### Linux (`.tar.gz` + `.deb`) & macOS (`.tar.gz` + `.dmg`)

```bash
chmod +x installer/build-packages.sh installer/install.sh
./installer/build-packages.sh --version 0.1.0 --rid linux-x64
# or on macOS:
./installer/build-packages.sh --version 0.1.0 --rid osx-arm64
```

## Cutting a Release

Pushing a version tag matching `v*.*.*` triggers `.github/workflows/release.yml`, which builds Windows, Linux, and macOS packages, smoke-tests the CLI on all three OSes, merges `checksums.txt`, and publishes a GitHub Release:

```bash
git tag v0.1.0
git push origin v0.1.0
```

You can also trigger `.github/workflows/release.yml` manually via **Actions -> Build & Publish Installers -> Run workflow** to produce test artifacts without creating a GitHub Release.
