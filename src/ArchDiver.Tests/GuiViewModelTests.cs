using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using ArchDiver.Core.Models;
using ArchDiver.GUI.Controls;
using ArchDiver.GUI.Services;
using ArchDiver.GUI.ViewModels;
using ArchDiver.Shared.Models;
using Xunit;

namespace ArchDiver.Tests;

/// <summary>
/// Domain Use Case Test Suite for ArchDiver Architecture Exploration & GUI.
/// Validates user journeys and architectural analysis capabilities.
/// </summary>
public class GuiViewModelTests
{
    private static Graph CreateSampleArchitectureGraph()
    {
        var graph = new Graph();
        var comp1 = new Node { Id = 1, Name = "CoreComponent", Type = NodeType.Component, Features = new double[] { 1 } };
        var comp2 = new Node { Id = 2, Name = "ServiceComponentA", Type = NodeType.Component, Features = new double[] { 2 } };
        var comp3 = new Node { Id = 3, Name = "ServiceComponentB", Type = NodeType.Component, Features = new double[] { 3 } };

        graph.Nodes.Add(comp1);
        graph.Nodes.Add(comp2);
        graph.Nodes.Add(comp3);

        graph.Edges.Add(new Edge { SourceId = 1, TargetId = 2, Type = EdgeType.ComponentContainsComponent });
        graph.Edges.Add(new Edge { SourceId = 1, TargetId = 3, Type = EdgeType.ComponentContainsComponent });
        graph.Edges.Add(new Edge { SourceId = 2, TargetId = 3, Type = EdgeType.ComponentContainsComponent });

        return graph;
    }

    #region Use Case 1: Workspace & Project Lifecycle

    [Fact]
    public void UseCase_LaunchApplication_PresentsReadyWorkspaceForProjectSelection()
    {
        // When an architect starts ArchDiver without an active project
        var vm = new MainWindowViewModel();

        // The system presents the initial workspace selector without preloading synthetic or residual projects
        Assert.False(vm.IsProjectLoaded);
        Assert.Empty(vm.Nodes);
        Assert.Empty(vm.Edges);
        Assert.Null(vm.SelectedNode);
        Assert.False(string.IsNullOrWhiteSpace(vm.StatusText));
    }

    [Fact]
    public void UseCase_CloseActiveProject_ResetsStateAndReturnsToWorkspaceSelection()
    {
        // Given an architect is inspecting an active architecture project
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());
        Assert.True(vm.IsProjectLoaded);
        Assert.NotEmpty(vm.Nodes);

        // When the architect closes the active project to switch repositories
        vm.CloseProject();

        // The workspace is cleanly reset and ready for the next project
        Assert.False(vm.IsProjectLoaded);
        Assert.Empty(vm.Nodes);
        Assert.Empty(vm.Edges);
        Assert.Null(vm.SelectedNode);
    }

    #endregion

    #region Use Case 2: Component-Level Architecture Discovery

    [Fact]
    public void UseCase_ExploreArchitecture_IsolatesComponentBoundariesAndFiltersClasses()
    {
        // Given an analyzed system containing high-level components and granular internal classes
        var vm = new MainWindowViewModel();
        var mixedGraph = new Graph();
        mixedGraph.Nodes.Add(new Node { Id = 1, Name = "AuthSubsystem", Type = NodeType.Component });
        mixedGraph.Nodes.Add(new Node { Id = 2, Name = "JwtTokenHelper", Type = NodeType.Class });
        mixedGraph.Nodes.Add(new Node { Id = 3, Name = "UserSubsystem", Type = NodeType.Component });
        mixedGraph.Edges.Add(new Edge { SourceId = 1, TargetId = 3, Type = EdgeType.ComponentContainsComponent });

        // When the high-level architecture view is loaded
        vm.LoadGraph(mixedGraph);

        // The visualization strictly isolates Component boundaries, hiding class-level clutter
        Assert.Equal(2, vm.Nodes.Count);
        Assert.All(vm.Nodes, n => Assert.Equal(NodeType.Component, n.Type));
        Assert.Contains(vm.Nodes, n => n.Name == "AuthSubsystem");
        Assert.Contains(vm.Nodes, n => n.Name == "UserSubsystem");
    }

    [Fact]
    public void UseCase_ExploreArchitecture_PopulatesSubsystemsAndInterComponentDependencies()
    {
        // Given a codebase with interconnected subsystems and smell evaluations
        var vm = new MainWindowViewModel();
        var graph = CreateSampleArchitectureGraph();
        var smells = new Dictionary<int, float> { { 2, 0.85f } };

        // When loading the architecture
        vm.LoadGraph(graph, smells);

        // Subsystems and their dependencies are accurately rendered
        Assert.Equal(3, vm.Nodes.Count);
        Assert.Equal(3, vm.Edges.Count);
        Assert.Equal(3, vm.NodeCount);
        Assert.Equal(3, vm.EdgeCount);

        var serviceNode = vm.Nodes.First(n => n.Id == 2);
        Assert.True(serviceNode.HasSmell);
        Assert.Equal(0.85f, serviceNode.SmellScore);
    }

    #endregion

    #region Use Case 3: Architectural Smell Identification & Risk Prioritization

    [Fact]
    public void UseCase_IdentifyArchitecturalSmells_FlagsHighConfidenceGodComponents()
    {
        // Given a component evaluated by the GNN model with high smell confidence
        var node = new Node { Id = 10, Name = "CentralManager", Type = NodeType.Component, Features = [] };

        var highSmellVm = new NodeViewModel(node, 0, 0, 0.82f);
        var lowSmellVm = new NodeViewModel(node, 0, 0, 0.40f);

        // High confidence triggers God Component classification with High severity
        Assert.True(highSmellVm.HasSmell);
        Assert.Equal("God Component", highSmellVm.SmellName);
        Assert.Equal(NodeSeverity.High, highSmellVm.Severity);

        // Low confidence remains classified as clean
        Assert.False(lowSmellVm.HasSmell);
        Assert.Equal("Clean Component", lowSmellVm.SmellName);
        Assert.Equal(NodeSeverity.Low, lowSmellVm.Severity);
    }

    [Fact]
    public void UseCase_SummarizeProjectHealth_AggregatesSmellSeverityMetrics()
    {
        // Given an architecture with clean, medium, and high severity components
        var vm = new MainWindowViewModel();
        var graph = new Graph();
        graph.Nodes.Add(new Node { Id = 1, Name = "CleanService", Type = NodeType.Component });
        graph.Nodes.Add(new Node { Id = 2, Name = "WarningService", Type = NodeType.Component });
        graph.Nodes.Add(new Node { Id = 3, Name = "GodComponentService", Type = NodeType.Component });

        var smells = new Dictionary<int, float>
        {
            { 1, 0.20f },
            { 2, 0.55f },
            { 3, 0.85f }
        };

        // When the project is analyzed
        vm.LoadGraph(graph, smells);

        // Executive summary cards report accurate severity distribution
        Assert.Equal(2, vm.TotalSmellsCount);
        Assert.Equal(1, vm.HighSeverityCount);
        Assert.Equal(1, vm.MediumSeverityCount);
        Assert.Equal(0, vm.LowSeverityCount);
    }

    #endregion

    #region Use Case 4: Deep Component Inspection & AST Complexity Metrics

    [Fact]
    public void UseCase_InspectComponent_PresentsRealMethodComplexityAndAverages()
    {
        // Given a parsed component with AST extracted method metrics
        var vm = new MainWindowViewModel();
        var graph = new Graph();
        graph.Nodes.Add(new Node { Id = 1, Name = "PaymentGateway", Type = NodeType.Component });

        var realMethods = new Dictionary<string, List<MethodResult>>
        {
            ["PaymentGateway"] = new List<MethodResult>
            {
                new() { Name = "ExecuteTransaction", AccessLevel = "Public", LinesOfCode = 45, CyclomaticComplexity = 6, Params = ["amount", "token"], UniqueLocalIdentifiers = 8 },
                new() { Name = "VerifySignature", AccessLevel = "Private", LinesOfCode = 20, CyclomaticComplexity = 4, Params = ["sig"], UniqueLocalIdentifiers = 4 }
            }
        };

        // When inspecting the component
        vm.LoadGraph(graph, null, realMethods);

        var node = vm.Nodes.First(n => n.Name == "PaymentGateway");

        // The inspector presents constituent method metrics
        Assert.True(node.HasMethods);
        Assert.Equal(2, node.Methods.Count);

        var m1 = node.Methods[0];
        Assert.Equal("ExecuteTransaction", m1.Name);
        Assert.Equal("Public", m1.AccessLevel);
        Assert.Equal(45, m1.LinesOfCode);
        Assert.Equal(6, m1.CyclomaticComplexity);
        Assert.Equal(8, m1.UniqueLocalIdentifiers);

        // Overall component complexity averages are derived from real methods
        Assert.Equal(5, node.AverageCyclomaticComplexity); // (6 + 4) / 2
        Assert.Equal(12, node.UniqueIdentifiersCount);      // 8 + 4
    }

    [Fact]
    public void UseCase_InspectComponent_HandlesPureNamespaceOrContractComponentsWithoutMethods()
    {
        // Given a component that acts as a schema, namespace, or data contract without methods
        var node = new Node { Id = 1, Name = "ContractsNamespace", Type = NodeType.Component };
        var vm = new NodeViewModel(node);

        // The inspector accurately indicates no methods are declared without inventing synthetic records
        Assert.Empty(vm.Methods);
        Assert.False(vm.HasMethods);
        Assert.Equal(0, vm.AverageCyclomaticComplexity);
        Assert.Equal(0, vm.UniqueIdentifiersCount);
    }

    #endregion

    #region Use Case 5: Architecture Visual Exploration & Dependency Filtering

    [Fact]
    public void UseCase_VisualizeArchitecture_ForceDirectedLayoutDispersesComponents()
    {
        // Given a dense architecture graph
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());

        // When running force-directed simulation
        GraphLayoutEngine.ApplyForceDirectedLayout(vm.Nodes, vm.Edges, 400, 300, 30);

        // Components receive valid non-degenerate spatial coordinates
        foreach (var node in vm.Nodes)
        {
            Assert.False(double.IsNaN(node.X));
            Assert.False(double.IsNaN(node.Y));
        }
    }

    [Fact]
    public void UseCase_VisualizeArchitecture_CircularLayoutArrangesComponentsInRadialRing()
    {
        // Given multiple architecture components
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());

        // When applying circular layout
        GraphLayoutEngine.ApplyCircularLayout(vm.Nodes, 400, 300, 200);

        // Components are positioned distinctly along angular paths
        var distinctPositions = vm.Nodes.Select(n => (Math.Round(n.X, 1), Math.Round(n.Y, 1))).Distinct().Count();
        Assert.True(distinctPositions > 1);
    }

    [Fact]
    public void UseCase_FilterDependencies_TogglesContainmentEdgesToHighlightBehavioralCouplings()
    {
        // Given an architecture graph containing containment hierarchies
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());

        // When the architect hides containment edges to focus purely on behavioral couplings
        vm.ShowContainsEdges = false;
        foreach (var edge in vm.Edges.Where(e => e.Type == EdgeType.ComponentContainsComponent))
        {
            Assert.False(edge.IsVisible);
        }

        // When re-enabling containment edges
        vm.ShowContainsEdges = true;
        Assert.Contains(vm.Edges, e => e.IsVisible && e.Type == EdgeType.ComponentContainsComponent);
    }

    #endregion

    #region Use Case 6: Architecture Authoring & Subsystem Modification

    [Fact]
    public void UseCase_AuthorArchitecture_AddNewSubsystemComponent()
    {
        // Given an active architecture
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());
        int initialCount = vm.Nodes.Count;

        // When an architect adds a new subsystem component
        vm.NewNodeName = "NotificationSubsystem";
        vm.NewNodeType = NodeType.Component;
        vm.AddNode();

        // The subsystem is registered and immediately selected
        Assert.Equal(initialCount + 1, vm.Nodes.Count);
        Assert.NotNull(vm.SelectedNode);
        Assert.Equal("NotificationSubsystem", vm.SelectedNode!.Name);
        Assert.Equal(NodeType.Component, vm.SelectedNode.Type);
    }

    [Fact]
    public void UseCase_AuthorArchitecture_DeleteSubsystemAndPruneConnectedEdges()
    {
        // Given an active architecture with connected subsystems
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());
        var nodeToDelete = vm.Nodes.First(n => n.Id == 1);
        int initialNodeCount = vm.Nodes.Count;
        int connectedEdgesCount = vm.Edges.Count(e => e.Source == nodeToDelete || e.Target == nodeToDelete);
        int initialEdgeCount = vm.Edges.Count;

        // When the architect removes the component
        vm.SelectedNode = nodeToDelete;
        vm.DeleteSelectedNode();

        // The component and all associated dependencies are pruned
        Assert.Null(vm.SelectedNode);
        Assert.Equal(initialNodeCount - 1, vm.Nodes.Count);
        Assert.Equal(initialEdgeCount - connectedEdgesCount, vm.Edges.Count);
        Assert.DoesNotContain(nodeToDelete, vm.Nodes);
    }

    [Fact]
    public void UseCase_AuthorArchitecture_ConnectSubsystemsWithDependencyEdge()
    {
        // Given two existing subsystems
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());
        var src = vm.Nodes.First(n => n.Id == 3);
        var dst = vm.Nodes.First(n => n.Id == 2);
        int initialEdgeCount = vm.Edges.Count;

        // When establishing a dependency between them
        vm.NewEdgeSource = src;
        vm.NewEdgeTarget = dst;
        vm.NewEdgeType = EdgeType.ComponentContainsComponent;
        vm.AddEdge();

        // The directional dependency is created
        Assert.Equal(initialEdgeCount + 1, vm.Edges.Count);
        Assert.Contains(vm.Edges, e => e.Source == src && e.Target == dst);
    }

    #endregion

    #region Use Case 7: End-to-End Codebase Analysis

    [Fact]
    public void UseCase_AnalyzeCodebase_ProcessesSourceDirectoryAndProducesGraph()
    {
        // Given an existing repository directory
        var service = new CoreGraphService();
        string sharedDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ArchDiver.Shared"));
        if (!Directory.Exists(sharedDir))
        {
            sharedDir = Path.GetFullPath("src/ArchDiver.Shared");
        }

        if (Directory.Exists(sharedDir))
        {
            // When analyzing the directory
            var output = service.AnalyzeDirectory(sharedDir);

            // Core extracts files, generates architecture graph, and computes smell predictions
            Assert.NotNull(output.Graph);
            Assert.NotEmpty(output.Graph.Nodes);
            Assert.True(output.ScannedFiles > 0);
            Assert.NotNull(output.SmellPredictions);
            Assert.NotNull(output.ComponentMethodsByName);
        }
    }

    #endregion

    #region Use Case 8: Folder Picker Service & Modular Architecture

    private class FakeFolderPickerService : IFolderPickerService
    {
        private readonly string? _returnPath;
        public FakeFolderPickerService(string? returnPath) => _returnPath = returnPath;
        public Task<string?> OpenFolderPickerAsync(string title = "Select Codebase Directory to Analyze with ArchDiver Core")
            => Task.FromResult(_returnPath);
    }

    [Fact]
    public async Task UseCase_BrowseFolder_UpdatesTargetDirectoryWhenSelected()
    {
        var fakePicker = new FakeFolderPickerService("/path/to/some/codebase");
        var vm = new MainWindowViewModel(folderPickerService: fakePicker);

        await vm.BrowseFolderCommand.ExecuteAsync(null);

        Assert.Equal("/path/to/some/codebase", vm.TargetDirectory);
    }

    [Fact]
    public async Task UseCase_BrowseFolder_PreservesDirectoryWhenCancelled()
    {
        var fakePicker = new FakeFolderPickerService(null);
        var vm = new MainWindowViewModel(folderPickerService: fakePicker);
        string initial = vm.TargetDirectory;

        await vm.BrowseFolderCommand.ExecuteAsync(null);

        Assert.Equal(initial, vm.TargetDirectory);
    }

    #endregion

    #region Use Case 9: Information Hierarchy (Component -> Classes -> Methods)

    [Fact]
    public void UseCase_InspectComponent_PresentsHierarchicalClassesAndMethods()
    {
        // Given a component containing multiple classes, each with constituent methods
        var node = new Node { Id = 1, Name = "PaymentSubsystem", Type = NodeType.Component };
        var nodeVm = new NodeViewModel(node);

        var class1 = new ClassMetricItem("PaymentGateway", 0.15, new[]
        {
            new MethodMetricItem("ChargeCard", "Public", 50, 7, 6),
            new MethodMetricItem("VerifyToken", "Private", 20, 3, 3)
        });

        var class2 = new ClassMetricItem("TransactionLedger", 0.05, new[]
        {
            new MethodMetricItem("RecordEntry", "Public", 30, 4, 4)
        });

        nodeVm.SetRealClasses(new[] { class1, class2 });

        // Component has hierarchical classes
        Assert.True(nodeVm.HasClasses);
        Assert.Equal(2, nodeVm.Classes.Count);
        Assert.True(nodeVm.HasMethods);
        Assert.Equal(3, nodeVm.Methods.Count);

        // Methods are nested under their respective classes
        Assert.Equal("PaymentGateway", nodeVm.Classes[0].Name);
        Assert.Equal(2, nodeVm.Classes[0].MethodsCount);
        Assert.Equal(70, nodeVm.Classes[0].LinesOfCode); // 50 + 20
        Assert.Equal(5, nodeVm.Classes[0].CyclomaticComplexity); // (7 + 3) / 2

        Assert.Equal("TransactionLedger", nodeVm.Classes[1].Name);
        Assert.Equal(1, nodeVm.Classes[1].MethodsCount);
        Assert.Equal(30, nodeVm.Classes[1].LinesOfCode);

        // Overall component averages aggregate across all classes
        Assert.Equal(13, nodeVm.UniqueIdentifiersCount); // 6 + 3 + 4
        Assert.Equal(5, nodeVm.AverageCyclomaticComplexity); // (7 + 3 + 4) / 3 = 4.67 -> 5
    }

    [Fact]
    public void UseCase_ClassMetricItem_AccordionTogglingExpandsAndCollapsesMethods()
    {
        var classItem = new ClassMetricItem("OrderProcessor", 0.2, new[]
        {
            new MethodMetricItem("ProcessOrder", "Public", 40, 5, 4)
        }, isExpanded: true);

        Assert.True(classItem.IsExpanded);
        Assert.Equal("▼", classItem.ChevronIcon);

        classItem.ToggleCommand.Execute(null);

        Assert.False(classItem.IsExpanded);
        Assert.Equal("▶", classItem.ChevronIcon);
    }

    #endregion

    #region Use Case 10: Robust Probabilistic Node and Edge Selection

    [Fact]
    public void UseCase_ProbabilisticSelection_DirectCenterHitYieldsHighestConfidence()
    {
        var control = new GraphCanvasControl { Zoom = 1.0, PanX = 0, PanY = 0 };
        var node = new NodeViewModel(new Node { Id = 1, Name = "NodeA" }, x: 100, y: 100);

        // Click directly at the node center (100, 100)
        double centerProb = control.ComputeNodeProbability(node, new Point(100, 100));

        // Click near the border (120, 100) -> inside the 48px box (radius 24)
        double innerProb = control.ComputeNodeProbability(node, new Point(120, 100));

        // Direct center hit has maximum confidence (~1.0)
        Assert.True(centerProb >= 0.98);
        Assert.True(centerProb > innerProb);
        Assert.True(innerProb >= 0.90);
    }

    [Fact]
    public void UseCase_ProbabilisticSelection_ProximityDecaysWithGaussianFalloff()
    {
        var control = new GraphCanvasControl { Zoom = 1.0, PanX = 0, PanY = 0 };
        var node = new NodeViewModel(new Node { Id = 1, Name = "NodeA" }, x: 100, y: 100);

        // Inside node border (radius = 24, so 120 is inside, 130 is 6px outside)
        double probAt6px = control.ComputeNodeProbability(node, new Point(130, 100));
        // 20px outside
        double probAt20px = control.ComputeNodeProbability(node, new Point(144, 100));
        // 100px away
        double probAt100px = control.ComputeNodeProbability(node, new Point(224, 100));

        Assert.True(probAt6px > probAt20px);
        Assert.True(probAt20px > probAt100px);
        Assert.True(probAt6px >= 0.70); // Remains easily selectable near the border
        Assert.True(probAt100px < 0.01); // Effectively zero likelihood far away
    }

    [Fact]
    public void UseCase_ProbabilisticSelection_NodeTakesPrecedenceOverIncidentEdgeNearEndpoint()
    {
        var control = new GraphCanvasControl { Zoom = 1.0, PanX = 0, PanY = 0 };
        var src = new NodeViewModel(new Node { Id = 1, Name = "NodeA" }, x: 100, y: 100);
        var tgt = new NodeViewModel(new Node { Id = 2, Name = "NodeB" }, x: 300, y: 100);
        var edge = new EdgeViewModel(new Edge { SourceId = 1, TargetId = 2 }, src, tgt);

        // Click 10px from source node along the edge line: (110, 100)
        // This is inside the source node!
        double nodeProb = control.ComputeNodeProbability(src, new Point(110, 100));
        double edgeProb = control.ComputeEdgeProbability(edge, new Point(110, 100));

        // Node must strictly win over the edge near the endpoint
        Assert.True(nodeProb > edgeProb);
        Assert.True(nodeProb >= 0.90);
        Assert.True(edgeProb < 0.40);
    }

    #endregion

    #region Use Case 11: Selection Synchronization, Edge Type Filtering & Path Disambiguation

    [Fact]
    public void UseCase_SelectionState_SynchronizesIsSelectedAcrossNodesAndEdges()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateSampleArchitectureGraph());

        var node1 = vm.Nodes[0];
        var node2 = vm.Nodes[1];
        var edge1 = vm.Edges[0];

        vm.SelectedNode = node1;
        Assert.True(node1.IsSelected);
        Assert.False(node2.IsSelected);

        vm.SelectedNode = node2;
        Assert.False(node1.IsSelected);
        Assert.True(node2.IsSelected);

        vm.SelectedEdge = edge1;
        Assert.False(node2.IsSelected);
        Assert.True(edge1.IsSelected);

        vm.SelectedEdge = null;
        Assert.False(edge1.IsSelected);
    }

    [Fact]
    public void UseCase_FilterDependencies_PreservesAndTogglesLiftedImportEdges()
    {
        var vm = new MainWindowViewModel();
        var graph = new Graph();
        graph.Nodes.Add(new Node { Id = 1, Name = "Billing", Type = NodeType.Component });
        graph.Nodes.Add(new Node { Id = 2, Name = "Payments", Type = NodeType.Component });
        graph.Nodes.Add(new Node { Id = 3, Name = "InvoiceService", Type = NodeType.Class });
        graph.Nodes.Add(new Node { Id = 4, Name = "CardProcessor", Type = NodeType.Class });
        graph.Edges.Add(new Edge { SourceId = 1, TargetId = 3, Type = EdgeType.ComponentContainsClass });
        graph.Edges.Add(new Edge { SourceId = 2, TargetId = 4, Type = EdgeType.ComponentContainsClass });
        graph.Edges.Add(new Edge { SourceId = 3, TargetId = 4, Type = EdgeType.ClassImportsClass });

        vm.LoadGraph(graph);

        var liftedImport = Assert.Single(vm.Edges);
        Assert.Equal(EdgeType.ClassImportsClass, liftedImport.Type);
        Assert.True(liftedImport.IsVisible);

        vm.ShowImportsEdges = false;
        Assert.False(liftedImport.IsVisible);

        vm.ShowImportsEdges = true;
        Assert.True(liftedImport.IsVisible);
    }

    [Fact]
    public void UseCase_AnalyzeCodebase_DisambiguatesDuplicateLeafDirectoryNamesAndCleansUpTempDir()
    {
        string tempProject = Path.Combine(Path.GetTempPath(), "archdiver_dup_leaf_test_" + Guid.NewGuid().ToString("N"));
        string dirA = Path.Combine(tempProject, "FeatureA", "Models");
        string dirB = Path.Combine(tempProject, "FeatureB", "Models");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        try
        {
            File.WriteAllText(Path.Combine(dirA, "OrderModel.cs"), "namespace FeatureA.Models { public class OrderModel { public void Save() {} } }");
            File.WriteAllText(Path.Combine(dirB, "CustomerModel.cs"), "namespace FeatureB.Models { public class CustomerModel { public void Load() {} } }");

            var beforeTempDirs = Directory.GetDirectories(Path.GetTempPath(), "archdiver_gui_*").ToHashSet(StringComparer.OrdinalIgnoreCase);

            var service = new CoreGraphService();
            var output = service.AnalyzeDirectory(tempProject);

            var afterTempDirs = Directory.GetDirectories(Path.GetTempPath(), "archdiver_gui_*").ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.Empty(afterTempDirs.Except(beforeTempDirs));

            var vm = new MainWindowViewModel();
            vm.LoadFromCoreOutput(output);

            var modelNodes = vm.Nodes.Where(n => n.Name == "Models").ToList();
            Assert.Equal(2, modelNodes.Count);

            var classSets = modelNodes.Select(n => n.Classes.Select(c => c.Name).ToList()).ToList();
            Assert.Contains(classSets, s => s.Count == 1 && s[0] == "OrderModel");
            Assert.Contains(classSets, s => s.Count == 1 && s[0] == "CustomerModel");
        }
        finally
        {
            if (Directory.Exists(tempProject))
            {
                Directory.Delete(tempProject, true);
            }
        }
    }

    #endregion
}
