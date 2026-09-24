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
    private double _panX = 150.0;

    [ObservableProperty]
    private double _panY = 100.0;

    [ObservableProperty]
    private bool _showGrid = true;

    [ObservableProperty]
    private bool _showEdgeLabels = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private bool _showContainsEdges = true;

    [ObservableProperty]
    private bool _showImportsEdges = true;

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

    [ObservableProperty]
    private int _detectedSmellsCount;

    // Quick Add Node inputs
    [ObservableProperty]
    private string _newNodeName = string.Empty;

    [ObservableProperty]
    private NodeType _newNodeType = NodeType.Class;

    // Quick Add Edge inputs
    [ObservableProperty]
    private NodeViewModel? _newEdgeSource;

    [ObservableProperty]
    private NodeViewModel? _newEdgeTarget;

    [ObservableProperty]
    private EdgeType _newEdgeType = EdgeType.ClassImportsClass;

    public IReadOnlyList<NodeType> AvailableNodeTypes { get; } = Enum.GetValues<NodeType>();
    public IReadOnlyList<EdgeType> AvailableEdgeTypes { get; } = Enum.GetValues<EdgeType>();

    public int NodeCount => Nodes.Count;
    public int EdgeCount => Edges.Count;

    public MainWindowViewModel(ICoreGraphService? coreGraphService = null)
    {
        _coreGraphService = coreGraphService ?? new CoreGraphService();

        // Default target directory: try src/ if in repo root, else current directory
        string curDir = Directory.GetCurrentDirectory();
        string srcDir = Path.Combine(curDir, "src");
        TargetDirectory = Directory.Exists(srcDir) ? srcDir : curDir;

        // Auto-run analysis with Core on startup if valid directory exists
        if (Directory.Exists(TargetDirectory))
        {
            _ = AnalyzeDirectoryAsync();
        }
    }

    partial void OnSelectedNodeChanged(NodeViewModel? value)
    {
        if (value != null)
        {
            SelectedEdge = null;
            UpdateHighlights(value);
            StatusText = $"Selected Node: #{value.Id} {value.Name} ({value.TypeDisplayName})";
        }
        else if (SelectedEdge == null)
        {
            ClearHighlights();
            StatusText = $"Graph loaded with {NodeCount} nodes and {EdgeCount} edges.";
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
            StatusText = $"Selected Edge: {value.Source.Name} ➔ {value.Target.Name} ({value.Type})";
        }
        else if (SelectedNode == null)
        {
            ClearHighlights();
            StatusText = $"Graph loaded with {NodeCount} nodes and {EdgeCount} edges.";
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
        DetectedSmellsCount = output.SmellPredictions.Values.Count(v => v >= 0.75f);

        LoadGraph(output.Graph, output.SmellPredictions);
    }

    /// <summary>
    /// Loads a generic ArchDiver Graph into ViewModels, computes node degrees, and applies layout.
    /// </summary>
    public void LoadGraph(Graph graph, Dictionary<int, float>? smellPredictions = null)
    {
        Nodes.Clear();
        Edges.Clear();
        SelectedNode = null;
        SelectedEdge = null;

        var nodeMap = new Dictionary<int, NodeViewModel>();

        foreach (var node in graph.Nodes)
        {
            float smell = 0f;
            if (smellPredictions != null && smellPredictions.TryGetValue(node.Id, out float score))
            {
                smell = score;
            }

            var vm = new NodeViewModel(node, 0, 0, smell);
            nodeMap[node.Id] = vm;
            Nodes.Add(vm);
        }

        foreach (var edge in graph.Edges)
        {
            if (nodeMap.TryGetValue(edge.SourceId, out var src) &&
                nodeMap.TryGetValue(edge.TargetId, out var tgt))
            {
                var edgeVm = new EdgeViewModel(edge, src, tgt);
                Edges.Add(edgeVm);
            }
        }

        RecalculateDegrees();
        UpdateEdgeVisibility();

        // Automatically position nodes using Force-Directed layout
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 450, 300, 60);

        OnPropertyChanged(nameof(NodeCount));
        OnPropertyChanged(nameof(EdgeCount));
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

    [RelayCommand]
    public void RunForceDirectedLayout()
    {
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 450, 300, 80);
        StatusText = "Force-Directed Layout applied.";
    }

    [RelayCommand]
    public void RunCircularLayout()
    {
        GraphLayoutEngine.ApplyCircularLayout(Nodes, 450, 300, 240);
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
        PanX = 150.0;
        PanY = 100.0;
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
            Type = NewNodeType,
            Features = Array.Empty<double>()
        };

        var vm = new NodeViewModel(node, 400 + (Random.Shared.NextDouble() - 0.5) * 100, 300 + (Random.Shared.NextDouble() - 0.5) * 100);
        Nodes.Add(vm);
        SelectedNode = vm;
        NewNodeName = string.Empty;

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
