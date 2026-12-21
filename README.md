# ArchDiver

ArchDiver is an AI-driven codebase analysis tool designed to detect architectural smells, such as feature concentration. By leveraging Tree-sitter to parse code into a language-independent Intermediate Representation (IR), ArchDiver utilizes Graph Neural Networks to analyze structural dependencies.

## Key Features

- **Desktop GUI (Avalonia UI):** Interactive architecture graph explorer with a summary dashboard and node inspector for component, class, and method metrics.
- **Interactive CLI:** Real-time feedback with status spinners and progress indicators.
- **AI-Powered Analysis:** Detects architectural smells using embedded ONNX models.
- **True Single-File Distribution:** Fully self-contained executable for easy deployment.
- **Multi-Language Support:** C#, Java, and Python support via Tree-sitter.
- **Robust Error Reporting:** Detailed summaries of analysis failures with troubleshooting tips.
- **Diagnostic Logging:** Automatic file logging for detailed analysis traces.

## Installation

### Windows

- **Graphical Installer (`.msi`)** *(recommended for Desktop GUI & CLI)*:
  Download `ArchDiver-<version>-win-x64.msi` (or `win-arm64`) from [GitHub Releases](https://github.com/Yet-Another-Software-Team/ArchDiver/releases). The installer lets you choose **ArchDiver Desktop GUI**, **ArchDiver CLI** (adds `archdiver` to `PATH`), or both.
- **Command-Line One-Liner (PowerShell — no admin required):**
  ```powershell
  # Install both Desktop GUI and CLI
  irm https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.ps1 | iex

  # Install CLI only (or -Component gui)
  & ([scriptblock]::Create((irm https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.ps1))) -Component cli

  # Uninstall
  & ([scriptblock]::Create((irm https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.ps1))) -Uninstall
  ```

### Linux & macOS

- **Command-Line One-Liner:**
  ```bash
  # Install both Desktop GUI and CLI
  curl -fsSL https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.sh | sh

  # Install CLI only (or --component gui)
  curl -fsSL https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.sh | sh -s -- --component cli

  # Uninstall
  curl -fsSL https://raw.githubusercontent.com/Yet-Another-Software-Team/ArchDiver/main/installer/install.sh | sh -s -- --uninstall
  ```
- **Native Packages (from [GitHub Releases](https://github.com/Yet-Another-Software-Team/ArchDiver/releases)):**
  - **Debian / Ubuntu (`.deb`):** `sudo apt install ./archdiver_<version>_amd64.deb`
  - **macOS (`.dmg`):** Open `ArchDiver-<version>-osx-arm64.dmg` (or `osx-x64`) and drag `ArchDiver.app` to Applications.

## Getting Started (Building from Source)

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Building from Source
To build the entire solution and run tests:
```bash
# Clone the repository
git clone https://github.com/Yet-Another-Software-Team/ArchDiver.git
cd ArchDiver

# Build the solution
dotnet build ArchDiver.slnx

# Run tests
dotnet test ArchDiver.slnx
```

### Running the GUI
To launch the cross-platform Avalonia desktop application from the repository root:
```bash
dotnet run --project src/ArchDiver.GUI
```
Once launched, open a target project directory from the welcome screen to run smell analysis, explore the interactive dependency graph, and inspect component, class, and method metrics. For GUI architecture and debugging instructions (Avalonia Developer Tools `F12` inspector & IDE debugging), see [src/ArchDiver.GUI/README.md](src/ArchDiver.GUI/README.md).

### Packaging & Installers
To build local release archives and native installers (Windows `.msi` + `.zip`, Linux `.deb` + `.tar.gz`, macOS `.dmg` + `.tar.gz`), see [installer/README.md](installer/README.md):
```powershell
# Windows (.msi + .zip + checksums)
.\installer\build-packages.ps1 -Version 0.1.0 -Rid win-x64
```
```bash
# Linux / macOS
./installer/build-packages.sh --version 0.1.0
```

## CLI Reference

### Smell Analysis
The `analyze` command runs the full pipeline—exploration, graph construction, and AI-driven smell detection.

```bash
archdiver analyze <directory_path> [model_path] [--show-all] [--max-depth <n>]
```
- `<directory_path>`: The root directory of the project to analyze.
- `[model_path]`: (Optional) Path to a custom ONNX model. Defaults to the built-in model.
- `--show-all`: Displays all predictions, even those below the confidence threshold.
- `--max-depth`: Maximum directory recursion depth (default: 10).

### Directory Exploration
The `explore` command recursively scans a directory and extracts semantic concepts to TOML artifacts.

```bash
archdiver explore <directory_path> [--max-depth <n>]
```

### Configuration
Manage your `archdiver.toml` configuration. ArchDiver automatically searches for the nearest `archdiver.toml` by looking in the current directory and parent directories.

```bash
archdiver config [path]        # Show current config from nearest archdiver.toml (path is optional)
archdiver config create [path] # Create default config at current or specified path (path is optional)
```
If `[path]` is a directory, `archdiver.toml` will be created inside it.

## Supported Languages

| Language | Extension | Provider |
|----------|-----------|----------|
| C#       | `.cs`      | `CSharpLanguageProvider` |
| Python   | `.py`      | `PythonLanguageProvider` |
| Java     | `.java`    | `JavaLanguageProvider` |

## Project Structure

- `src/ArchDiver.Core`: Core framework containing the microkernel and extraction pipeline.
- `src/ArchDiver.Cli`: Command-line entry point.
- `src/ArchDiver.GUI`: Avalonia UI desktop application for interactive graph visualization and inspection (see [GUI README](src/ArchDiver.GUI/README.md)).
- `src/ArchDiver.Parser`: Tree-sitter based parsing and concept extraction.
- `src/ArchDiver.SmellAnalyzer`: ONNX-based architectural smell detection.
- `src/ArchDiver.Shared`: Shared models and graph definitions.

## License

MIT License - see the [LICENSE](LICENSE) file for details.
