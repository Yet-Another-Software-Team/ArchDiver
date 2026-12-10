using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using ArchDiver.Core.Infrastructure;
using ArchDiver.Core.Models;
using ArchDiver.Core.Pipeline;
using ArchDiver.Parser.Infrastructure;
using ArchDiver.Shared.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArchDiver.GUI.Services;

public record ClassMetricInfo(
    string Name,
    double Lcom,
    List<string> Attributes,
    List<MethodResult> Methods
);

public record CoreAnalysisOutput(
    Graph Graph,
    Dictionary<int, float> SmellPredictions,
    int ScannedFiles,
    string TargetDirectory,
    string ArtifactsDirectory,
    Dictionary<string, List<MethodResult>> ComponentMethodsByName,
    Dictionary<string, List<ClassMetricInfo>>? ComponentClassesByName = null,
    Dictionary<int, List<ClassMetricInfo>>? ComponentClassesByNodeId = null
);

public interface ICoreGraphService
{
    CoreAnalysisOutput AnalyzeDirectory(string targetDirectory, Action<string, double>? progress = null);
    CoreAnalysisOutput BuildFromArtifacts(string artifactsDirectory);
}

public class CoreGraphService : ICoreGraphService
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<CoreGraphService> _logger;

    public CoreGraphService(ILoggerFactory? loggerFactory = null)
    {
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = _loggerFactory.CreateLogger<CoreGraphService>();
    }

    public CoreAnalysisOutput AnalyzeDirectory(string targetDirectory, Action<string, double>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(targetDirectory) || !Directory.Exists(targetDirectory))
        {
            throw new DirectoryNotFoundException($"Target directory not found: {targetDirectory}");
        }

        string fullPath = Path.GetFullPath(targetDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string rootFolderName = Path.GetFileName(fullPath);
        var configManager = new TomlConfigManager();
        string? configPath = configManager.FindConfig(fullPath);
        ProjectConfig config = configPath != null ? configManager.Load(configPath) : configManager.GetDefault();

        var analysisEngine = Bootstrapper.Initialize(_loggerFactory);
        var pipelineLogger = _loggerFactory.CreateLogger<PipelineControlUnit>();
        var pipeline = new PipelineControlUnit(analysisEngine, pipelineLogger);

        string tempOutDir = Path.Combine(Path.GetTempPath(), "archdiver_gui_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempOutDir);

        int scannedFiles = 0;
        var componentMethodsByName = new Dictionary<string, List<MethodResult>>(StringComparer.OrdinalIgnoreCase);
        var componentClassesByName = new Dictionary<string, List<ClassMetricInfo>>(StringComparer.OrdinalIgnoreCase);
        var classesByRelativeDir = new Dictionary<string, List<ClassMetricInfo>>(StringComparer.OrdinalIgnoreCase);
        var resultsLock = new Lock();

        try
        {
            var explorerLogger = _loggerFactory.CreateLogger<DirectoryExplorer>();
            var exporter = new TomlExporter();

            var explorer = new DirectoryExplorer(
                pipeline,
                explorerLogger,
                config.Analysis.MaxDepth,
                config.Analysis.IgnorePatterns,
                (filePath, result) =>
                {
                    string relativePath = Path.GetRelativePath(fullPath, filePath);
                    string? directoryName = Path.GetDirectoryName(relativePath);
                    string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(relativePath);

                    string fileOutputDir = Path.Combine(tempOutDir, directoryName ?? "");
                    exporter.Export(result, fileOutputDir, fileNameWithoutExtension);

                    string normalizedRelDir = NormalizeRelativeDir(directoryName);
                    string compKey = string.IsNullOrEmpty(directoryName)
                        ? rootFolderName
                        : Path.GetFileName(directoryName);

                    lock (resultsLock)
                    {
                        if (!componentMethodsByName.TryGetValue(compKey, out var methodList))
                        {
                            methodList = new List<MethodResult>();
                            componentMethodsByName[compKey] = methodList;
                        }

                        if (!componentClassesByName.TryGetValue(compKey, out var classList))
                        {
                            classList = new List<ClassMetricInfo>();
                            componentClassesByName[compKey] = classList;
                        }

                        if (!classesByRelativeDir.TryGetValue(normalizedRelDir, out var dirClassList))
                        {
                            dirClassList = new List<ClassMetricInfo>();
                            classesByRelativeDir[normalizedRelDir] = dirClassList;
                        }

                        foreach (var comp in result.Components)
                        {
                            string className = string.IsNullOrEmpty(comp.Name) || comp.Name == "UnnamedComponent"
                                ? fileNameWithoutExtension
                                : comp.Name;

                            var classInfo = new ClassMetricInfo(className, comp.Lcom, comp.Attribute, comp.Methods);
                            classList.Add(classInfo);
                            dirClassList.Add(classInfo);
                            methodList.AddRange(comp.Methods);
                        }
                    }
                });

            progress?.Invoke("Exploring codebase files...", 0.1);
            explorer.Explore(fullPath, (current, total) =>
            {
                scannedFiles = total;
                progress?.Invoke($"Parsed {current}/{total} source files...", 0.1 + 0.6 * ((double)current / Math.Max(1, total)));
            });

            progress?.Invoke("Building code graph from Core module output...", 0.75);
            var graph = pipeline.BuildAndStoreGraph(tempOutDir);

            // Rename synthetic temp root component to the actual target folder name
            // and map each component node ID to its exact relative directory path to avoid leaf-name collisions.
            var componentClassesByNodeId = MapComponentClassesByNodeId(graph, tempOutDir, rootFolderName, classesByRelativeDir);

            progress?.Invoke("Evaluating architectural smells with Core...", 0.9);
            Dictionary<int, float> predictions = new();
            try
            {
                if (graph.Nodes.Count > 0)
                {
                    predictions = pipeline.AnalyzeSmells();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ONNX smell inference failed for {TargetDirectory}; falling back to empty smell predictions.", fullPath);
            }

            progress?.Invoke("Complete", 1.0);
            return new CoreAnalysisOutput(
                graph,
                predictions,
                scannedFiles,
                fullPath,
                string.Empty,
                componentMethodsByName,
                componentClassesByName,
                componentClassesByNodeId);
        }
        finally
        {
            if (Directory.Exists(tempOutDir))
            {
                try { Directory.Delete(tempOutDir, true); }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to clean up temporary GUI artifacts directory: {TempDir}", tempOutDir);
                }
            }
        }
    }

    public CoreAnalysisOutput BuildFromArtifacts(string artifactsDirectory)
    {
        if (string.IsNullOrWhiteSpace(artifactsDirectory) || !Directory.Exists(artifactsDirectory))
        {
            throw new DirectoryNotFoundException($"Artifacts directory not found: {artifactsDirectory}");
        }

        var analysisEngine = Bootstrapper.Initialize(_loggerFactory);
        var pipelineLogger = _loggerFactory.CreateLogger<PipelineControlUnit>();
        var pipeline = new PipelineControlUnit(analysisEngine, pipelineLogger);

        var graph = pipeline.BuildAndStoreGraph(artifactsDirectory);
        Dictionary<int, float> predictions = new();
        try
        {
            if (graph.Nodes.Count > 0)
            {
                predictions = pipeline.AnalyzeSmells();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ONNX smell inference failed for artifacts directory {ArtifactsDirectory}.", artifactsDirectory);
        }

        int scannedFiles = Directory.GetFiles(artifactsDirectory, "*.toml", SearchOption.AllDirectories).Length;

        return new CoreAnalysisOutput(graph, predictions, scannedFiles, artifactsDirectory, artifactsDirectory, new Dictionary<string, List<MethodResult>>());
    }

    private static string NormalizeRelativeDir(string? relativeDir)
    {
        if (string.IsNullOrWhiteSpace(relativeDir) || relativeDir == ".")
        {
            return string.Empty;
        }

        return relativeDir
            .Replace('\\', '/')
            .Trim('/');
    }

    private static Dictionary<int, List<ClassMetricInfo>> MapComponentClassesByNodeId(
        Graph graph,
        string tempOutDir,
        string rootFolderName,
        Dictionary<string, List<ClassMetricInfo>> classesByRelativeDir)
    {
        var result = new Dictionary<int, List<ClassMetricInfo>>();
        var compNodes = graph.Nodes.Where(n => n.Type == NodeType.Component).ToDictionary(n => n.Id);
        if (compNodes.Count == 0)
        {
            return result;
        }

        var childrenByParent = new Dictionary<int, List<int>>();
        var childIds = new HashSet<int>();
        foreach (var edge in graph.Edges)
        {
            if (edge.Type == EdgeType.ComponentContainsComponent &&
                compNodes.ContainsKey(edge.SourceId) &&
                compNodes.ContainsKey(edge.TargetId))
            {
                if (!childrenByParent.TryGetValue(edge.SourceId, out var children))
                {
                    children = new List<int>();
                    childrenByParent[edge.SourceId] = children;
                }
                children.Add(edge.TargetId);
                childIds.Add(edge.TargetId);
            }
        }

        string tempRootName = Path.GetFileName(tempOutDir);
        var rootNode = compNodes.Values.FirstOrDefault(n => !childIds.Contains(n.Id))
            ?? compNodes.Values.FirstOrDefault(n => string.Equals(n.Name, tempRootName, StringComparison.OrdinalIgnoreCase));

        if (rootNode == null)
        {
            return result;
        }

        if (string.Equals(rootNode.Name, tempRootName, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(rootFolderName))
        {
            rootNode.Name = rootFolderName;
        }

        var queue = new Queue<(int NodeId, string RelPath)>();
        var visited = new HashSet<int> { rootNode.Id };
        queue.Enqueue((rootNode.Id, string.Empty));

        while (queue.Count > 0)
        {
            var (nodeId, relPath) = queue.Dequeue();

            if (classesByRelativeDir.TryGetValue(relPath, out var classes) && classes.Count > 0)
            {
                result[nodeId] = classes;
            }

            if (childrenByParent.TryGetValue(nodeId, out var children))
            {
                foreach (int childId in children)
                {
                    if (!visited.Add(childId)) continue;
                    string childName = compNodes[childId].Name;
                    string childRelPath = string.IsNullOrEmpty(relPath) ? childName : $"{relPath}/{childName}";
                    queue.Enqueue((childId, childRelPath));
                }
            }
        }

        return result;
    }
}
