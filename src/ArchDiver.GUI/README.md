# ArchDiver.GUI - Avalonia UI PoC

This project is a Proof of Concept (PoC) desktop application evaluating **Avalonia UI** for [Issue #12: Explores GUI Framework](https://github.com/Yet-Another-Software-Team/ArchDiver/issues/12).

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

### Component Breakdown

- **`Components/Welcome/`**: Material onboarding card with elevated paper surface, directory selection input, and capability chips.
- **`Components/SummaryDashboard/`**: Executive KPI cards with elevation drop shadows (Total Smells, High Severity Error Red, Medium Warning Amber, Low Info Violet) and action triggers.
- **`Components/GraphToolbar/`**: Canvas header with layout action buttons (`FORCE`, `CIRCLE`, `RESET`, `TOGGLE SUMMARY`).
- **`Components/GraphCanvas/`**: Viewport containing [`GraphCanvasControl`](Controls/GraphCanvasControl.cs), floating action button (FAB) zoom controls, and Material status pill.
- **`Components/NodeInspector/`**: Sidebar inspector displaying detected smell alert card, overall metrics, and constituent method breakdowns.
- **`Components/MethodMetricCard/`**: Expandable accordion card displaying AST method complexity metrics with access-level chip badges.
- **`Services/IFolderPickerService.cs`**: Decoupled service abstraction for native folder picking, allowing full testability without window dependencies.

## Running the Application

From the repository root:

```bash
dotnet run --project src/ArchDiver.GUI
```

To run all unit tests:

```bash
dotnet test
```
