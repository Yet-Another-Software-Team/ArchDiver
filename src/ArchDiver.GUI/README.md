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
 [PipelineControlUnit] ◄────────────── [GraphBuilder]
           │
           ├────────► [Graph Output: Nodes & Edges] ──► [GraphCanvasControl]
           │
           └────────► [SmellDetector (ONNX)] ─────────► [Node Smell Badges & Inspector]
```

### Features

1. **Live Codebase Analysis via `ArchDiver.Core`**:
   - Analyzes C#, Java, and Python source code files using `ICodeAnalysisEngine` (`TreeSitter`).
   - Executes `DirectoryExplorer` and exports semantic IR via `TomlExporter`.
   - Constructs the dependency graph via `PipelineControlUnit.BuildAndStoreGraph`.
   - Runs GNN architectural smell detection via `PipelineControlUnit.AnalyzeSmells`.

2. **Interactive Graph Canvas (`GraphCanvasControl`)**:
   - **Nodes**: Visualizes `Component` (module) and `Class` nodes with dynamic sizing.
   - **Edges**: Visualizes `ComponentContainsComponent`, `ComponentContainsClass`, `ClassContainedByComponent`, and `ClassImportsClass` relationships.
   - **Smell Indicators**: High-confidence smell predictions (≥ 0.75) are automatically highlighted with an alert ring and `SMELL` badge.
   - **User Interactions**: Drag-and-drop node positioning, mouse wheel zoom, pan, and real-time element selection.

3. **Layout Engines**:
   - **Force-Directed Layout**: Dynamic spring simulation arranging nodes based on edge topology.
   - **Circular Layout**: Layered circular layout grouping components and classes.

4. **Sidebar Inspector**:
   - Two-way binding for editing node names and types in real time.
   - Readout of GNN features vector and ONNX smell confidence scores.
   - Live graph editing: add custom nodes and edges, delete elements.
   - Search filter to highlight nodes matching search text.

## Running the Application

From the repository root:

```bash
dotnet run --project src/ArchDiver.GUI
```

To run all unit tests:

```bash
dotnet test
```
