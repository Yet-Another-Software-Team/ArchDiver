using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ArchDiver.Core.Models;
using ArchDiver.GUI.Services;
using ArchDiver.Shared.Models;

namespace ArchDiver.GUI.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly IFolderPickerService _folderPickerService;
    private readonly ICoreGraphService _coreGraphService;
    private Graph? _currentGraph;

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private double _zoom = 1.0;

    [ObservableProperty]
    private double _panX = 0.0;

    [ObservableProperty]
    private double _panY = 0.0;

    [ObservableProperty]
    private NodeViewModel? _selectedNode;

    [ObservableProperty]
    private EdgeViewModel? _selectedEdge;

    [ObservableProperty]
    private string _searchFilter = string.Empty;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _showContainsEdges = true;

    [ObservableProperty]
    private bool _showImportsEdges = true;

    [ObservableProperty]
    private string _newNodeName = string.Empty;

    [ObservableProperty]
    private NodeType _newNodeType = NodeType.Component;

    [ObservableProperty]
    private NodeViewModel? _newEdgeSource;

    [ObservableProperty]
    private NodeViewModel? _newEdgeTarget;

    [ObservableProperty]
    private EdgeType _newEdgeType = EdgeType.ComponentContainsClass;

    [ObservableProperty]
    private string _targetDirectory = string.Empty;

    [ObservableProperty]
    private bool _isAnalyzing;

    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    private string _progressMessage = "Ready";

    [ObservableProperty]
    private int _scannedFileCount;

    // View state toggles matching mockup
    [ObservableProperty]
    private bool _isSummaryVisible = true;

    [ObservableProperty]
    private bool _isProjectLoaded;

    // Summary Metric Aggregations
    [ObservableProperty]
    private int _totalSmellsCount;

    [ObservableProperty]
    private int _highSeverityCount;

    [ObservableProperty]
    private int _mediumSeverityCount;

    [ObservableProperty]
    private int _lowSeverityCount;

    public ObservableCollection<NodeViewModel> Nodes { get; } = new();
    public ObservableCollection<EdgeViewModel> Edges { get; } = new();

    public int NodeCount => Nodes.Count;
    public int EdgeCount => Edges.Count;
    public bool HasSelectedNode => SelectedNode != null;

    public MainWindowViewModel()
        : this(new DesktopFolderPickerService(), new CoreGraphService())
    {
    }

    public MainWindowViewModel(IFolderPickerService folderPickerService, ICoreGraphService? coreGraphService = null)
    {
        _folderPickerService = folderPickerService;
        _coreGraphService = coreGraphService ?? new CoreGraphService();

        // Default workspace is in ready state (Splash screen displayed)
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

        var appRuntimeClass = new ClassMetricItem("AppRuntime", 0.12, new[]
        {
            new MethodMetricItem("Run", "Public", 85, 24, 12, isExpanded: true),
            new MethodMetricItem("InitializeKernel", "Private", 32, 8, 5, isExpanded: false),
            new MethodMetricItem("DispatchLoop", "Internal", 42, 14, 8, isExpanded: false)
        }, isExpanded: true);

        var pipelineClass = new ClassMetricItem("PipelineCoordinator", 0.28, new[]
        {
            new MethodMetricItem("ProcessPipelines", "Public", 65, 18, 9, isExpanded: false),
            new MethodMetricItem("HandleFailover", "Protected", 25, 6, 3, isExpanded: false)
        }, isExpanded: false);

        main.SetRealClasses(new[] { appRuntimeClass, pipelineClass });

        var add = new NodeViewModel(new Node { Id = 2, Name = "AddStrategy", Type = NodeType.Component }, 530, 160, 0.05f);
        add.Severity = NodeSeverity.Low;
        add.SetRealClasses(new[]
        {
            new ClassMetricItem("AddStrategy", 0.0, new[]
            {
                new MethodMetricItem("Execute", "Public", 15, 2, 3, isExpanded: true)
            })
        });

        var exp = new NodeViewModel(new Node { Id = 3, Name = "ExponentStrategy", Type = NodeType.Component }, 360, 390, 0.10f);
        exp.Severity = NodeSeverity.Low;

        var math = new NodeViewModel(new Node { Id = 4, Name = "math", Type = NodeType.Component }, 280, 280, 0.00f);
        math.Severity = NodeSeverity.Low;

        var minus = new NodeViewModel(new Node { Id = 5, Name = "MinusStrategy", Type = NodeType.Component }, 530, 390, 0.45f);
        minus.Severity = NodeSeverity.Medium;
        minus.SmellName = "Cyclic Dependency";
        minus.SetRealClasses(new[]
        {
            new ClassMetricItem("MinusStrategy", 0.0, new[]
            {
                new MethodMetricItem("Execute", "Public", 15, 2, 3, isExpanded: true)
            })
        });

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

    partial void OnSelectedNodeChanged(NodeViewModel? oldValue, NodeViewModel? newValue)
    {
        if (oldValue != null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue != null)
        {
            newValue.IsSelected = true;
        }

        OnPropertyChanged(nameof(HasSelectedNode));

        if (newValue != null)
        {
            SelectedEdge = null;
            UpdateHighlights(newValue);
            StatusText = $"Selected Node: {newValue.Name} • {newValue.Severity} Severity ({newValue.SmellName})";
        }
        else if (SelectedEdge == null)
        {
            ClearHighlights();
            StatusText = "Ready";
        }
    }

    partial void OnSelectedEdgeChanged(EdgeViewModel? oldValue, EdgeViewModel? newValue)
    {
        if (oldValue != null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue != null)
        {
            newValue.IsSelected = true;
            SelectedNode = null;
            ClearHighlights();
            newValue.Source.IsHighlighted = true;
            newValue.Target.IsHighlighted = true;
            StatusText = $"Selected Edge: {newValue.Source.Name} ➔ {newValue.Target.Name}";
        }
        else if (SelectedNode == null)
        {
            ClearHighlights();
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

    private void ReportProgress(string message, double progress)
    {
        if (Application.Current != null && !Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                ProgressMessage = message;
                ProgressValue = progress;
            });
            return;
        }

        ProgressMessage = message;
        ProgressValue = progress;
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
                _coreGraphService.AnalyzeDirectory(TargetDirectory, ReportProgress));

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
        LoadGraph(
            output.Graph,
            output.SmellPredictions,
            output.ComponentMethodsByName,
            output.ComponentClassesByName,
            output.ComponentClassesByNodeId);
        IsProjectLoaded = true;
    }

    /// <summary>
    /// Loads a generic ArchDiver Graph into ViewModels, computes node degrees, and applies layout.
    /// </summary>
    public void LoadGraph(
        Graph graph,
        Dictionary<int, float>? smellPredictions = null,
        Dictionary<string, List<MethodResult>>? componentMethods = null,
        Dictionary<string, List<ClassMetricInfo>>? componentClasses = null,
        Dictionary<int, List<ClassMetricInfo>>? componentClassesByNodeId = null)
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

            // Prefer exact node-ID keyed classes (avoids duplicate leaf folder name collisions),
            // falling back to name-keyed classes or flat methods.
            List<ClassMetricInfo>? resolvedClasses = null;
            if (componentClassesByNodeId != null &&
                componentClassesByNodeId.TryGetValue(node.Id, out var classesById) &&
                classesById.Count > 0)
            {
                resolvedClasses = classesById;
            }
            else if (componentClasses != null &&
                     componentClasses.TryGetValue(node.Name, out var classesByName) &&
                     classesByName.Count > 0)
            {
                resolvedClasses = classesByName;
            }

            if (resolvedClasses != null)
            {
                var classItems = resolvedClasses.Select(c => new ClassMetricItem(
                    c.Name,
                    c.Lcom,
                    c.Methods.Select(m => new MethodMetricItem(
                        m.Name,
                        m.AccessLevel,
                        m.LinesOfCode,
                        m.CyclomaticComplexity,
                        m.UniqueLocalIdentifiers > 0 ? m.UniqueLocalIdentifiers : Math.Max(1, m.Params.Count),
                        isExpanded: false
                    )),
                    isExpanded: true
                )).ToList();

                vm.SetRealClasses(classItems);
            }
            else if (componentMethods != null && componentMethods.TryGetValue(node.Name, out var methodsList) && methodsList.Count > 0)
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

        var addedEdgeKeys = new HashSet<(int, int, EdgeType)>();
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
                EdgeType projectedType = edge.Type == EdgeType.ClassImportsClass
                    ? EdgeType.ClassImportsClass
                    : EdgeType.ComponentContainsComponent;

                if (addedEdgeKeys.Add((srcId, tgtId, projectedType)))
                {
                    var edgeVm = new EdgeViewModel(new Edge
                    {
                        SourceId = srcId,
                        TargetId = tgtId,
                        Type = projectedType
                    }, src, tgt);
                    Edges.Add(edgeVm);
                }
            }
        }

        UpdateEdgeVisibility();
        RecalculateDegrees();
        UpdateSeverityCounts();

        // Initial Layout
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 600, 450, 45);

        StatusText = $"Loaded architecture graph with {Nodes.Count} components and {Edges.Count} dependencies.";
        IsProjectLoaded = true;
    }

    [RelayCommand]
    public void CloseProject()
    {
        Nodes.Clear();
        Edges.Clear();
        SelectedNode = null;
        SelectedEdge = null;
        _currentGraph = null;
        IsProjectLoaded = false;
        TotalSmellsCount = 0;
        HighSeverityCount = 0;
        MediumSeverityCount = 0;
        LowSeverityCount = 0;
        StatusText = "Project closed. Ready to open another repository.";
    }

    [RelayCommand]
    public void ToggleSummary()
    {
        IsSummaryVisible = !IsSummaryVisible;
    }

    public void RecalculateDegrees()
    {
        foreach (var n in Nodes)
        {
            n.InDegree = 0;
            n.OutDegree = 0;
        }

        foreach (var e in Edges)
        {
            e.Source.OutDegree++;
            e.Target.InDegree++;
        }
    }

    private void UpdateSeverityCounts()
    {
        TotalSmellsCount = Nodes.Count(n => n.HasSmell);
        HighSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.High);
        MediumSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.Medium);
        LowSeverityCount = Nodes.Count(n => n.Severity == NodeSeverity.Low && n.HasSmell);
    }

    [RelayCommand]
    public void RunForceDirectedLayout()
    {
        GraphLayoutEngine.ApplyForceDirectedLayout(Nodes, Edges, 600, 450, 50);
        StatusText = "Applied Force-Directed Layout.";
    }

    [RelayCommand]
    public void RunCircularLayout()
    {
        GraphLayoutEngine.ApplyCircularLayout(Nodes, 600, 450, 240);
        StatusText = "Applied Circular Layout.";
    }

    [RelayCommand]
    public void ResetView()
    {
        Zoom = 1.0;
        PanX = 0;
        PanY = 0;
        StatusText = "View reset to default.";
    }

    [RelayCommand]
    public void ZoomIn()
    {
        Zoom = Math.Min(Zoom * 1.2, 3.5);
    }

    [RelayCommand]
    public void ZoomOut()
    {
        Zoom = Math.Max(Zoom / 1.2, 0.25);
    }

    public void AddNode()
    {
        if (string.IsNullOrWhiteSpace(NewNodeName)) return;

        int newId = Nodes.Count > 0 ? Nodes.Max(n => n.Id) + 1 : 1;
        var node = new Node
        {
            Id = newId,
            Name = NewNodeName.Trim(),
            Type = NewNodeType,
            Features = []
        };

        var vm = new NodeViewModel(node, 300, 200, 0f);
        Nodes.Add(vm);
        SelectedNode = vm;
        NewNodeName = string.Empty;
        StatusText = $"Added node '{vm.Name}'.";
    }

    public void DeleteSelectedNode()
    {
        if (SelectedNode == null) return;

        var nodeToRemove = SelectedNode;
        var connectedEdges = Edges.Where(e => e.Source == nodeToRemove || e.Target == nodeToRemove).ToList();

        foreach (var edge in connectedEdges)
        {
            Edges.Remove(edge);
        }

        Nodes.Remove(nodeToRemove);
        SelectedNode = null;
        RecalculateDegrees();
        UpdateSeverityCounts();
        StatusText = $"Deleted node '{nodeToRemove.Name}'.";
    }

    public void AddEdge()
    {
        if (NewEdgeSource == null || NewEdgeTarget == null || NewEdgeSource == NewEdgeTarget) return;

        bool exists = Edges.Any(e => e.Source == NewEdgeSource && e.Target == NewEdgeTarget);
        if (exists) return;

        var edge = new Edge
        {
            SourceId = NewEdgeSource.Id,
            TargetId = NewEdgeTarget.Id,
            Type = NewEdgeType
        };

        var vm = new EdgeViewModel(edge, NewEdgeSource, NewEdgeTarget);
        Edges.Add(vm);
        RecalculateDegrees();
        StatusText = $"Added edge '{NewEdgeSource.Name} -> {NewEdgeTarget.Name}'.";
    }

    public void DeleteSelectedEdge()
    {
        if (SelectedEdge == null) return;

        var edgeToRemove = SelectedEdge;
        Edges.Remove(edgeToRemove);
        SelectedEdge = null;
        RecalculateDegrees();
        StatusText = "Deleted selected edge.";
    }
}
