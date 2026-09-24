using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArchDiver.GUI.Services;
using ArchDiver.GUI.ViewModels;
using ArchDiver.Shared.Models;
using Xunit;

namespace ArchDiver.Tests;

public class GuiViewModelTests
{
    private static Graph CreateTestGraph()
    {
        var graph = new Graph();
        var comp = new Node { Id = 1, Name = "CoreComponent", Type = NodeType.Component, Features = new double[] { 1 } };
        var cls1 = new Node { Id = 2, Name = "ServiceA", Type = NodeType.Class, Features = new double[] { 2 } };
        var cls2 = new Node { Id = 3, Name = "ServiceB", Type = NodeType.Class, Features = new double[] { 3 } };

        graph.Nodes.Add(comp);
        graph.Nodes.Add(cls1);
        graph.Nodes.Add(cls2);

        graph.Edges.Add(new Edge { SourceId = 1, TargetId = 2, Type = EdgeType.ComponentContainsClass });
        graph.Edges.Add(new Edge { SourceId = 1, TargetId = 3, Type = EdgeType.ComponentContainsClass });
        graph.Edges.Add(new Edge { SourceId = 2, TargetId = 3, Type = EdgeType.ClassImportsClass });

        return graph;
    }

    [Fact]
    public void LoadGraph_PopulatesNodesAndEdgesFromCoreGraph()
    {
        var vm = new MainWindowViewModel();
        var graph = CreateTestGraph();
        var smells = new Dictionary<int, float> { { 2, 0.85f } };

        vm.LoadGraph(graph, smells);

        Assert.Equal(3, vm.Nodes.Count);
        Assert.Equal(3, vm.Edges.Count);
        Assert.Equal(3, vm.NodeCount);
        Assert.Equal(3, vm.EdgeCount);

        var serviceANode = vm.Nodes.First(n => n.Id == 2);
        Assert.True(serviceANode.HasSmell);
        Assert.Equal(0.85f, serviceANode.SmellScore);
    }

    [Fact]
    public void NodeViewModel_SmellThreshold_SetsHasSmellAccurately()
    {
        var node = new Node { Id = 10, Name = "SmellyClass", Type = NodeType.Class, Features = Array.Empty<double>() };

        var highSmellVm = new NodeViewModel(node, 0, 0, 0.82f);
        Assert.True(highSmellVm.HasSmell);

        var lowSmellVm = new NodeViewModel(node, 0, 0, 0.40f);
        Assert.False(lowSmellVm.HasSmell);
    }

    [Fact]
    public void AddNode_IncreasesNodeCountAndSelectsNewNode()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());
        int initialCount = vm.Nodes.Count;

        vm.NewNodeName = "MyTestComponent";
        vm.NewNodeType = NodeType.Component;
        vm.AddNode();

        Assert.Equal(initialCount + 1, vm.Nodes.Count);
        Assert.NotNull(vm.SelectedNode);
        Assert.Equal("MyTestComponent", vm.SelectedNode!.Name);
        Assert.Equal(NodeType.Component, vm.SelectedNode.Type);
    }

    [Fact]
    public void DeleteSelectedNode_RemovesNodeAndConnectedEdges()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());
        var nodeToDelete = vm.Nodes.First(n => n.Id == 1);
        int initialNodeCount = vm.Nodes.Count;
        int connectedEdgesCount = vm.Edges.Count(e => e.Source == nodeToDelete || e.Target == nodeToDelete);
        int initialEdgeCount = vm.Edges.Count;

        vm.SelectedNode = nodeToDelete;
        vm.DeleteSelectedNode();

        Assert.Null(vm.SelectedNode);
        Assert.Equal(initialNodeCount - 1, vm.Nodes.Count);
        Assert.Equal(initialEdgeCount - connectedEdgesCount, vm.Edges.Count);
        Assert.DoesNotContain(nodeToDelete, vm.Nodes);
    }

    [Fact]
    public void AddEdge_CreatesNewEdgeBetweenNodes()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());
        var src = vm.Nodes.First(n => n.Id == 3);
        var dst = vm.Nodes.First(n => n.Id == 2);

        int initialEdgeCount = vm.Edges.Count;

        vm.NewEdgeSource = src;
        vm.NewEdgeTarget = dst;
        vm.NewEdgeType = EdgeType.ClassImportsClass;
        vm.AddEdge();

        Assert.Equal(initialEdgeCount + 1, vm.Edges.Count);
        Assert.Contains(vm.Edges, e => e.Source == src && e.Target == dst && e.Type == EdgeType.ClassImportsClass);
    }

    [Fact]
    public void EdgeFilters_HideOrShowEdgesByType()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());

        // Turn off contains edges
        vm.ShowContainsEdges = false;

        foreach (var edge in vm.Edges)
        {
            if (edge.Type == EdgeType.ComponentContainsClass)
            {
                Assert.False(edge.IsVisible);
            }
        }

        // Turn contains edges back on
        vm.ShowContainsEdges = true;
        Assert.Contains(vm.Edges, e => e.IsVisible && e.Type == EdgeType.ComponentContainsClass);
    }

    [Fact]
    public void GraphLayoutEngine_CircularLayout_AssignsDistinctCoordinates()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());
        GraphLayoutEngine.ApplyCircularLayout(vm.Nodes, 400, 300, 200);

        var distinctPositions = vm.Nodes.Select(n => (Math.Round(n.X, 1), Math.Round(n.Y, 1))).Distinct().Count();
        Assert.True(distinctPositions > 1);
    }

    [Fact]
    public void GraphLayoutEngine_ForceDirected_RunsWithoutError()
    {
        var vm = new MainWindowViewModel();
        vm.LoadGraph(CreateTestGraph());
        GraphLayoutEngine.ApplyForceDirectedLayout(vm.Nodes, vm.Edges, 400, 300, 30);

        foreach (var node in vm.Nodes)
        {
            Assert.False(double.IsNaN(node.X));
            Assert.False(double.IsNaN(node.Y));
        }
    }

    [Fact]
    public void CoreGraphService_AnalyzesDirectory_ReturnsValidGraph()
    {
        var service = new CoreGraphService();
        // Analyze src/ArchDiver.Shared directory using ArchDiver.Core
        string sharedDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ArchDiver.Shared"));
        if (!Directory.Exists(sharedDir))
        {
            sharedDir = Path.GetFullPath("src/ArchDiver.Shared");
        }

        if (Directory.Exists(sharedDir))
        {
            var output = service.AnalyzeDirectory(sharedDir);

            Assert.NotNull(output.Graph);
            Assert.NotEmpty(output.Graph.Nodes);
            Assert.True(output.ScannedFiles > 0);
            Assert.NotNull(output.SmellPredictions);
        }
    }
}
