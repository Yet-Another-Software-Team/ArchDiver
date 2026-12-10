# ArchDiver.GUI

Cross-platform desktop application for ArchDiver built with **Avalonia UI**.

## Core Integration Architecture

Unlike static UI mockups or presets, `ArchDiver.GUI` directly integrates with the **`ArchDiver.Core`** module to parse source code, build architecture graphs, and detect architectural smells:

```
[Target Codebase Directory]
           │
           ▼
 [DirectoryExplorer]  ──(Extract IR)──► [TomlExporter]
           │                                 │
           ▼                                 ▼
 [PipelineControlUnit] ◄─────────────── [GraphBuilder]
           │
           ├────────► [Graph Output: Nodes & Edges] ──► [GraphCanvasControl]
           │
           └────────► [SmellDetector (ONNX)] ────────► [Node Smell Badges & Inspector]
```

## Material UI Design System & Component Directory Structure

Each UI component has its own dedicated directory pairing its `.axaml` template and `.axaml.cs` code-behind file, mirroring standard frontend framework component architecture:

```
src/ArchDiver.GUI/
├── Components/
│   ├── ClassMetricCard/
│   │   ├── ClassMetricCardComponent.axaml
│   │   └── ClassMetricCardComponent.axaml.cs
│   ├── GraphCanvas/
│   │   ├── GraphCanvasView.axaml
│   │   └── GraphCanvasView.axaml.cs
│   ├── GraphToolbar/
│   │   ├── GraphToolbarComponent.axaml
│   │   └── GraphToolbarComponent.axaml.cs
│   ├── MethodMetricCard/
│   │   ├── MethodMetricCardComponent.axaml
│   │   └── MethodMetricCardComponent.axaml.cs
│   ├── NodeInspector/
│   │   ├── NodeInspectorComponent.axaml
│   │   └── NodeInspectorComponent.axaml.cs
│   ├── SummaryDashboard/
│   │   ├── SummaryDashboardComponent.axaml
│   │   └── SummaryDashboardComponent.axaml.cs
│   └── Welcome/
│       ├── WelcomeComponent.axaml
│       └── WelcomeComponent.axaml.cs
├── Views/
│   ├── MainWindow.axaml
│   └── MainWindow.axaml.cs
├── Services/
│   ├── IFolderPickerService.cs
│   └── DesktopFolderPickerService.cs
└── Controls/
    └── GraphCanvasControl.cs
```

## Information Hierarchy: Component ➔ Classes ➔ Methods

To support granular architectural inspection, component metrics are organized into a strict domain hierarchy:

1. **Component (Module / Package)**:
   - High-level architectural boundary, smell evaluations, and aggregated system metrics.
2. **Classes ([`ClassMetricCardComponent`](Components/ClassMetricCard/ClassMetricCardComponent.axaml))**:
   - Each component contains its constituent class definitions, displaying class names, LCOM cohesion scores, and total lines of code.
   - Accordion expand/collapse control (`IsExpanded`) for easy scanning of large subsystems.
3. **Methods ([`MethodMetricCardComponent`](Components/MethodMetricCard/MethodMetricCardComponent.axaml))**:
   - Nested underneath their parent class.
   - Displays access level badges, cyclomatic complexity, parameter list count, and unique local identifiers.

## Robust Probabilistic Node/Edge Selection

To eliminate jankiness, misclicks, and zoom sensitivity, [`GraphCanvasControl`](Controls/GraphCanvasControl.cs) uses a **screen-space Gaussian probability likelihood model**:

- **Zoom Invariance**: All distances are computed in screen coordinates ($P = \text{ScreenPoint}$), ensuring selection remains equally accurate whether zoomed in at 300% or zoomed out at 25%.
- **Node Likelihood**:
  - Direct hits on the rounded squircle card yield maximum confidence ($0.90 \le P \le 1.0$).
  - Proximity clicks fall off smoothly via Gaussian distribution ($\sigma_{node} = 18\text{px}$).
- **Edge Likelihood**:
  - Distance from pointer to edge line segment in screen space ($\sigma_{edge} = 10\text{px}$).
  - Penalty factor applies when clicking near node endpoints, ensuring user intent to select the node strictly takes precedence over incident edges.
- **Movement Hysteresis**:
  - A 4-pixel movement threshold is required before dragging commences, preventing accidental node displacement during standard selection clicks.

## Running the Application

From the repository root:

```bash
dotnet run --project src/ArchDiver.GUI
```

To run all unit tests:

```bash
dotnet test
```

To run tests with Cobertura code coverage (Microsoft.Testing.Platform + `coverlet.MTP`):

```bash
dotnet test -- --coverlet --coverlet-output-format cobertura
```

## Debugging the GUI

### Avalonia Developer Tools (Visual Tree, Styles & Bindings)

In `Debug` builds, `ArchDiver.GUI` references `AvaloniaUI.DiagnosticsSupport` and calls `this.AttachDeveloperTools()` in [`App.axaml.cs`](App.axaml.cs).

1. Install the standalone Avalonia Developer Tools global CLI tool (one-time setup; includes a free Community license):
   ```bash
   dotnet tool install --global AvaloniaUI.DeveloperTools
   ```
2. Launch the GUI in `Debug` mode:
   ```bash
   dotnet run --project src/ArchDiver.GUI
   ```
3. Focus the ArchDiver window and press **`F12`** to launch and attach Avalonia Developer Tools (`avdt`). On first launch, sign in with your Avalonia Portal account.
4. Press **`Ctrl+Shift+K`** (`Cmd+Shift+K` on macOS) to pick any UI element on screen and inspect its visual tree, layout bounds, styles, `DataContext`, and live property bindings.

### C# Debugger & Avalonia Trace Logs

- **IDE Debugging (Visual Studio, Rider, or VS Code with C# Dev Kit):** Set `src/ArchDiver.GUI/ArchDiver.GUI.csproj` as the startup project, place breakpoints in ViewModels, Services, or [`GraphCanvasControl.cs`](Controls/GraphCanvasControl.cs), and start debugging in `Debug` mode.
- **Trace Output:** [`Program.cs`](Program.cs) enables `.LogToTrace()`, routing Avalonia binding warnings, resource lookup issues, and layout diagnostics directly to your IDE's Debug Output panel.
