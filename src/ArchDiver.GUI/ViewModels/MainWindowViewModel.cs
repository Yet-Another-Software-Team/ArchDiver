using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ArchDiver.GUI.Services;
using ArchDiver.Shared.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ArchDiver.GUI.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly ICoreGraphService _coreGraphService;
    private readonly IFolderPickerService _folderPickerService;
    private Graph? _currentGraph;

    public ObservableCollection<NodeViewModel> Nodes { get; } = new();
    public ObservableCollection<EdgeViewModel> Edges { get; } = new();

    [ObservableProperty]
    private NodeViewModel? _selectedNode;

    [ObservableProperty]
    private EdgeViewModel? _selectedEdge;

    [ObservableProperty]
    private double _zoom = 1.0;

    [ObservableProperty]
    private double _panX = 140.0;

    [ObservableProperty]
    private double _panY = 60.0;

    [ObservableProperty]
    private bool _showGrid = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _statusText = "Ready";

    // Summary statistics
    [ObservableProperty]
    private int _totalSmellsCount = 3;

    [ObservableProperty]
    private int _highSeverityCount = 1;

    [ObservableProperty]
    private int _mediumSeverityCount = 1;

    [ObservableProperty]
    private int _lowSeverityCount = 1;

    [ObservableProperty]
    private bool _isProjectLoaded = false;

    [ObservableProperty]
    private bool _isSummaryVisible = true;

    // Edge filtering
    [ObservableProperty]
    private bool _showContainsEdges = true;

    [ObservableProperty]
    private bool _showImportsEdges = true;

    // Quick Add Node inputs
    [ObservableProperty]
    private string _newNodeName = string.Empty;

    [ObservableProperty]
    private NodeType _newNodeType = NodeType.Component;

    // Quick Add Edge inputs
    [ObservableProperty]
    private NodeViewModel? _newEdgeSource;

    [ObservableProperty]
    private NodeViewModel? _newEdgeTarget;

    [ObservableProperty]
    private EdgeType _newEdgeType = EdgeType.ClassImportsClass;

    // Core Pipeline properties
    [ObservableProperty]
    private string _targetDirectory = string.Empty;

    [ObservableProperty]
    private bool _isAnalyzing;

    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    private string _progressMessage = string.Empty;

    [ObservableProperty]
    private int _scannedFileCount;

    public int NodeCount => Nodes.Count;
    public int EdgeCount => Edges.Count;
    public bool HasSelectedNode => SelectedNode != null;

    public MainWindowViewModel(ICoreGraphService? coreGraphService = null, IFolderPickerService? folderPickerService = null)
    {
        _coreGraphService = coreGraphService ?? new CoreGraphService();
        _folderPickerService = folderPickerService ?? new DesktopFolderPickerService();

        string curDir = Directory.GetCurrentDirectory();
        TargetDirectory = curDir;

        // Start on splash screen without loading mock data
        IsProjectLoaded = false;
        StatusText = "Welcome to ArchDiver. Open a project directory to begin analysis.";
    }

    /// <summary>
    /// Prompts user to select a codebase directory via the injected folder picker service,
    /// then initiates analysis on that directory.
    /// </summary>
    [RelayCommand]
    public async Task BrowseFolderAsync()
    {
        var folder = await _folderPickerService.OpenFolderPickerAsync();
        if (!string.IsNullOrWhiteSpace(folder))
        {
            TargetDirectory = folder;
            await AnalyzeDirectoryAsync();
        }
    }

    /// <summary>
    /// Loads the exact sample architecture graph featured in the design mockup.
    /// </summary>
    public void LoadMockupSampleGraph()
    {
        Nodes.Clear();
        Edges.Clear();

        var main = new NodeViewModel(new Node { Id = 1, Name = "MainAppRuntime", Type = NodeType.Component }, 440, 290, 0.85f);
        main.Severity = NodeSeverity.High;
        main.SmellName = "God Component";
        main.AverageCyclomaticComplexity = 142;
        main.UniqueIdentifiersCount = 5;

        var add = new NodeViewModel(new Node { Id = 2, Name = "AddStrategy", Type = NodeType.Component }, 530, 160, 0.05f);
        add.Severity = NodeSeverity.Low;

        var exp = new NodeViewModel(new Node { Id = 3, Name = "ExponentStrategy", Type = NodeType.Component }, 360, 390, 0.10f);
        exp.Severity = NodeSeverity.Low;

        var math = new NodeViewModel(new Node { Id = 4, Name = "math", Type = NodeType.Component }, 280, 280, 0.00f);
        math.Severity = NodeSeverity.Low;

        var minus = new NodeViewModel(new Node { Id = 5, Name = "MinusStrategy", Type = NodeType.Component }, 530, 390, 0.45f);
        minus.Severity = NodeSeverity.Medium;
        minus.SmellName = "Cyclic Dependency";

        var foo = new NodeViewModel(new Node { Id = 6, Name = "Foo", Type = NodeType.Component }, 620, 290, 0.50f);
        foo.Severity = NodeSeverity.Medium;
        foo.SmellName = "Cyclic Dependency";

        var bar = new NodeViewModel(new Node { Id = 7, Name = "Bar", Type = NodeType.Component }, 670, 420, 0.48f);
        bar.Severity = NodeSeverity.Medium;
        bar.SmellName = "Cyclic Dependency";

        Nodes.Add(main);
        Nodes.Add(add);
        Nodes.Add(exp);
        Nodes.Add(math);
        Nodes.Add(minus);
        Nodes.Add(foo);
        Nodes.Add(bar);

        // Edges between components
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 1, TargetId = 2, Type = EdgeType.ComponentContainsComponent }, main, add));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 1, TargetId = 3, Type = EdgeType.ComponentContainsComponent }, main, exp));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 1, TargetId = 5, Type = EdgeType.ComponentContainsComponent }, main, minus));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 3, TargetId = 4, Type = EdgeType.ComponentContainsComponent }, exp, math));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 5, TargetId = 7, Type = EdgeType.ComponentContainsComponent }, minus, bar));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 7, TargetId = 6, Type = EdgeType.ComponentContainsComponent }, bar, foo));
        Edges.Add(new EdgeViewModel(new Edge { SourceId = 6, TargetId = 5, Type = EdgeType.ComponentContainsComponent }, foo, minus));

        RecalculateDegrees();
        UpdateSeverityCounts();

        // Select MainAppRuntime by default to showcase the rich inspector from the mockup
        SelectedNode = main;
    }

    partial void OnSelectedNodeChanged(NodeViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedNode));
        if (value != null)
        {
            SelectedEdge = null;
            UpdateHighlights(value);
            StatusText = $"Selected Node: {value.Name} • {value.Severity} Severity ({value.SmellName})";
        }
        else if (SelectedEdge == null)
        {
            ClearHighlights();
            StatusText = "Ready";
        }
    }

    partial void OnSelectedEdgeChanged(EdgeViewModel? value)
    {
        if (value != null)
        {
            SelectedNode = null;
            ClearHighlights();
            value.Source.IsHighlighted = true;
            value.Target.IsHighlighted = true;
            StatusText = $"Selected Edge: {value.Source.Name} ➔ {value.Target.Name}";
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            ClearHighlights();
            return;
        }

        string term = value.Trim().ToLowerInvariant();
        foreach (var node in Nodes)
        {
            node.IsHighlighted = node.Name.ToLowerInvariant().Contains(term);
        }
    }

    partial void OnShowContainsEdgesChanged(bool value)
    {
        UpdateEdgeVisibility();
    }

    partial void OnShowImportsEdgesChanged(bool value)
    {
        UpdateEdgeVisibility();
    }

    private void UpdateEdgeVisibility()
    {
        foreach (var edge in Edges)
        {
            bool isContains = edge.Type == EdgeType.ComponentContainsClass ||
                              edge.Type == EdgeType.ComponentContainsComponent ||
                              edge.Type == EdgeType.ClassContainedByComponent;

            bool isImports = edge.Type == EdgeType.ClassImportsClass;

            edge.IsVisible = (isContains && ShowContainsEdges) || (isImports && ShowImportsEdges);
        }
    }

    private void UpdateHighlights(NodeViewModel active)
    {
        foreach (var node in Nodes)
        {
            node.IsHighlighted = false;
        }

        foreach (var edge in Edges)
        {
            bool connected = edge.Source == active || edge.Target == active;
            edge.IsHighlighted = connected;
            if (connected)
            {
                edge.Source.IsHighlighted = true;
                edge.Target.IsHighlighted = true;
            }
        }
    }

    private void ClearHighlights()
    {
        foreach (var node in Nodes) node.IsHighlighted = false;
        foreach (var edge in Edges) edge.IsHighlighted = false;
    }

    /// <summary>
    /// Executes the ArchDiver Core analysis pipeline on the selected target directory
    /// and populates the graph visualization with the Core module's output.
    /// </summary>
    [RelayCommand]
    public async Task AnalyzeDirectoryAsync()
    {
        if (string.IsNullOrWhiteSpace(TargetDirectory) || !Directory.Exists(TargetDirectory))
        {
            StatusText = $"Invalid or non-existent path: {TargetDirectory}";
            return;
        }

        IsAnalyzing = true;
        ProgressValue = 0.0;
        ProgressMessage = "Initializing Core pipeline...";
        StatusText = $"Running ArchDiver Core pipeline on {TargetDirectory}...";

        try
        {
            var output = await Task.Run(() =>
                _coreGraphService.AnalyzeDirectory(TargetDirectory, (msg, prog) =>
                {
                    ProgressMessage = msg;
                    ProgressValue = prog;
                }));

            LoadFromCoreOutput(output);
            StatusText = $"Core Analysis Complete: Scanned {output.ScannedFiles} files. Generated {NodeCount} nodes and {EdgeCount} edges.";
        }
        catch (Exception ex)
        {
            StatusText = $"Core Analysis Error: {ex.Message}";
        }
        finally
        {
            IsAnalyzing = false;
            ProgressValue = 1.0;
            ProgressMessage = "Ready";
        }
    }

    /// <summary>
    /// Populates the visualization using output produced by ArchDiver Core pipeline.
    /// </summary>
    public void LoadFromCoreOutput(CoreAnalysisOutput output)
    {
        _currentGraph = output.Graph;
        ScannedFileCount = output.ScannedFiles;
        LoadGraph(output.Graph, output.SmellPredictions, output.ComponentMethodsByName);
        IsProjectLoaded = true;
    }

    /// <summary>
    /// Loads a generic ArchDiver Graph into ViewModels, computes node degrees, and applies layout.
    /// </summary>
    public void LoadGraph(
        Graph graph,
        Dictionary<int, float>? smellPredictions = null,
        Dictionary<string, List<ArchDiver.Core.Models.MethodResult>>? componentMethods = null)
    {
        Nodes.Clear();
        Edges.Clear();
        SelectedNode = null;
        SelectedEdge = null;

        var nodeMap = new Dictionary<int, NodeViewModel>();

        // Only include Component nodes in the graph (ignore Class and methods)
        var compNodes = graph.Nodes.Where(n => n.Type == NodeType.Component).ToList();

        // Map classes to their containing components to lift class dependencies to components
        var classToCompMap = new Dictionary<int, int>();
        foreach (var edge in graph.Edges)
        {
            if (edge.Type == EdgeType.ComponentContainsClass)
                classToCompMap[edge.TargetId] = edge.SourceId;
            else if (edge.Type == EdgeType.ClassContainedByComponent)
                classToCompMap[edge.SourceId] = edge.TargetId;
        }

        foreach (var node in compNodes)
        {
            float smell = 0f;
            if (smellPredictions != null && smellPredictions.TryGetValue(node.Id, out float score))
            {
                smell = score;
            }

            var vm = new NodeViewModel(node, 0, 0, smell);

            // Populate real methods if available for this component
            if (componentMethods != null && componentMethods.TryGetValue(node.Name, out var methodsList) && methodsList.Count > 0)
            {
                var methodItems = methodsList.Select(m => new MethodMetricItem(
                    m.Name,
                    m.AccessLevel,
                    m.LinesOfCode,
                    m.CyclomaticComplexity,
                    m.UniqueLocalIdentifiers > 0 ? m.UniqueLocalIdentifiers : Math.Max(1, m.Params.Count),
                    isExpanded: false
                )).ToList();

                vm.SetRealMethods(methodItems);
            }

            nodeMap[node.Id] = vm;
            Nodes.Add(vm);
        }

        var addedEdgePairs = new HashSet<(int, int)>();
        foreach (var edge in graph.Edges)
        {
            int srcId = edge.SourceId;
            int tgtId = edge.TargetId;

            if (!nodeMap.ContainsKey(srcId) && classToCompMap.TryGetValue(srcId, out int compSrc))
                srcId = compSrc;
            if (!nodeMap.ContainsKey(tgtId) && classToCompMap.TryGetValue(tgtId, out int compTgt))
                tgtId = compTgt;

            if (srcId != tgtId && nodeMap.TryGetValue(srcId, out var src) && nodeMap.TryGetValue(tgtId, out var tgt))
            {
                if (addedEdgePairs.Add((srcId, tgtId)))
                {
                    var edgeVm = new EdgeViewModel(new Edge
                    {
                        SourceId = srcId,
                        TargetId = tgtId,
                        Type = EdgeType.ComponentContainsComponent
                    }, src, tgt);
                    Edges.Add(edgeVm);
                }
            }
        }

        RecalculateDegrees();
        UpdateSeverityCounts();
        UpdateEdgeVisibility();

        // Position nodes using Force-Directed layout
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 480, 320, 60);

        if (Nodes.Count > 0)
        {
            // Pick highest severity node to select
            SelectedNode = Nodes.OrderByDescending(n => n.SmellScore).FirstOrDefault();
            IsProjectLoaded = true;
        }

        OnPropertyChanged(nameof(NodeCount));
        OnPropertyChanged(nameof(EdgeCount));
    }

    [RelayCommand]
    public void CloseProject()
    {
        Nodes.Clear();
        Edges.Clear();
        SelectedNode = null;
        SelectedEdge = null;
        IsProjectLoaded = false;
        StatusText = "Ready to open a project";
    }

    public void RecalculateDegrees()
    {
        foreach (var node in Nodes)
        {
            node.InDegree = 0;
            node.OutDegree = 0;
        }

        foreach (var edge in Edges)
        {
            edge.Source.OutDegree++;
            edge.Target.InDegree++;
        }
    }

    public void UpdateSeverityCounts()
    {
        HighSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.High);
        MediumSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.Medium);
        LowSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.Low && n.HasSmell);
        TotalSmellsCount = HighSeverityCount + MediumSeverityCount + LowSeverityCount;

        // If no smells found, reflect total analyzed nodes
        if (TotalSmellsCount == 0 && Nodes.Count > 0)
        {
            LowSeverityCount = Nodes.Count;
        }
    }

    [RelayCommand]
    public void ToggleSummary()
    {
        IsSummaryVisible = !IsSummaryVisible;
    }

    [RelayCommand]
    public void RunForceDirectedLayout()
    {
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 480, 320, 120);
        StatusText = "Force-Directed Layout applied.";
    }

    [RelayCommand]
    public void RunCircularLayout()
    {
        GraphLayoutEngine.ApplyCircularLayout(Nodes, 480, 320, 240);
        StatusText = "Circular Layout applied.";
    }

    [RelayCommand]
    public void ZoomIn()
    {
        Zoom = Math.Clamp(Zoom * 1.2, 0.25, 3.5);
    }

    [RelayCommand]
    public void ZoomOut()
    {
        Zoom = Math.Clamp(Zoom / 1.2, 0.25, 3.5);
    }

    [RelayCommand]
    public void ResetView()
    {
        Zoom = 1.0;
        PanX = 140.0;
        PanY = 60.0;
    }

    [RelayCommand]
    public void ClearSelection()
    {
        SelectedNode = null;
        SelectedEdge = null;
        ClearHighlights();
    }

    [RelayCommand]
    public void AddNode()
    {
        if (string.IsNullOrWhiteSpace(NewNodeName)) return;

        int nextId = Nodes.Count > 0 ? Nodes.Max(n => n.Id) + 1 : 1;
        var node = new Node
        {
            Id = nextId,
            Name = NewNodeName.Trim(),
            Type = NodeType.Component,
            Features = Array.Empty<double>()
        };

        var vm = new NodeViewModel(node, 400 + (Random.Shared.NextDouble() - 0.5) * 100, 300 + (Random.Shared.NextDouble() - 0.5) * 100);
        Nodes.Add(vm);
        SelectedNode = vm;
        NewNodeName = string.Empty;

        UpdateSeverityCounts();
        OnPropertyChanged(nameof(NodeCount));
        StatusText = $"Added node '{vm.Name}' (#{vm.Id}).";
    }

    [RelayCommand]
    public void DeleteSelectedNode()
    {
        if (SelectedNode == null) return;

        var node = SelectedNode;
        SelectedNode = null;

        var connectedEdges = Edges.Where(e => e.Source == node || e.Target == node).ToList();
        foreach (var edge in connectedEdges)
        {
            Edges.Remove(edge);
        }

        Nodes.Remove(node);
        RecalculateDegrees();
        UpdateSeverityCounts();

        OnPropertyChanged(nameof(NodeCount));
        OnPropertyChanged(nameof(EdgeCount));
        StatusText = $"Deleted node '{node.Name}' and its {connectedEdges.Count} connected edge(s).";
    }

    [RelayCommand]
    public void AddEdge()
    {
        if (NewEdgeSource == null || NewEdgeTarget == null || NewEdgeSource == NewEdgeTarget) return;

        bool exists = Edges.Any(e => e.Source == NewEdgeSource && e.Target == NewEdgeTarget && e.Type == NewEdgeType);
        if (exists)
        {
            StatusText = "Edge already exists.";
            return;
        }

        var edge = new Edge
        {
            SourceId = NewEdgeSource.Id,
            TargetId = NewEdgeTarget.Id,
            Type = NewEdgeType
        };

        var edgeVm = new EdgeViewModel(edge, NewEdgeSource, NewEdgeTarget);
        Edges.Add(edgeVm);
        SelectedEdge = edgeVm;

        RecalculateDegrees();
        UpdateEdgeVisibility();

        OnPropertyChanged(nameof(EdgeCount));
        StatusText = $"Added edge {NewEdgeSource.Name} ➔ {NewEdgeTarget.Name} ({NewEdgeType}).";
    }

    [RelayCommand]
    public void DeleteSelectedEdge()
    {
        if (SelectedEdge == null) return;

        var edge = SelectedEdge;
        SelectedEdge = null;
        Edges.Remove(edge);

        RecalculateDegrees();
        OnPropertyChanged(nameof(EdgeCount));
        StatusText = "Deleted selected edge.";
    }
}
