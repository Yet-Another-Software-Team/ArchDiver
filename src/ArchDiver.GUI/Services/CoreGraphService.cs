using System;
using System.Collections.Generic;
using System.IO;
using ArchDiver.Core.Infrastructure;
using ArchDiver.Core.Models;
using ArchDiver.Core.Pipeline;
using ArchDiver.Parser.Infrastructure;
using ArchDiver.Shared.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArchDiver.GUI.Services;

public record CoreAnalysisOutput(
    Graph Graph,
    Dictionary<int, float> SmellPredictions,
    int ScannedFiles,
    string TargetDirectory,
    string ArtifactsDirectory
);

public interface ICoreGraphService
{
    CoreAnalysisOutput AnalyzeDirectory(string targetDirectory, Action<string, double>? progress = null);
    CoreAnalysisOutput BuildFromArtifacts(string artifactsDirectory);
}

public class CoreGraphService : ICoreGraphService
{
    private readonly ILoggerFactory _loggerFactory;

    public CoreGraphService(ILoggerFactory? loggerFactory = null)
    {
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
    }

    public CoreAnalysisOutput AnalyzeDirectory(string targetDirectory, Action<string, double>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(targetDirectory) || !Directory.Exists(targetDirectory))
        {
            throw new DirectoryNotFoundException($"Target directory not found: {targetDirectory}");
        }

        string fullPath = Path.GetFullPath(targetDirectory);
        var configManager = new TomlConfigManager();
        string? configPath = configManager.FindConfig(fullPath);
        ProjectConfig config = configPath != null ? configManager.Load(configPath) : configManager.GetDefault();

        var analysisEngine = Bootstrapper.Initialize(_loggerFactory);
        var pipelineLogger = _loggerFactory.CreateLogger<PipelineControlUnit>();
        var pipeline = new PipelineControlUnit(analysisEngine, pipelineLogger);

        string tempOutDir = Path.Combine(Path.GetTempPath(), "archdiver_gui_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempOutDir);

        int scannedFiles = 0;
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
                });

            progress?.Invoke("Exploring codebase files...", 0.1);
            explorer.Explore(fullPath, (current, total) =>
            {
                scannedFiles = total;
                progress?.Invoke($"Parsed {current}/{total} source files...", 0.1 + 0.6 * ((double)current / Math.Max(1, total)));
            });

            progress?.Invoke("Building code graph from Core module output...", 0.75);
            var graph = pipeline.BuildAndStoreGraph(tempOutDir);

            progress?.Invoke("Evaluating architectural smells with Core...", 0.9);
            Dictionary<int, float> predictions = new();
            try
            {
                if (graph.Nodes.Count > 0)
                {
                    predictions = pipeline.AnalyzeSmells();
                }
            }
            catch
            {
                // Fallback gracefully if ONNX inference encounters unsupported shape or graph
            }

            progress?.Invoke("Complete", 1.0);
            return new CoreAnalysisOutput(graph, predictions, scannedFiles, fullPath, tempOutDir);
        }
        catch
        {
            if (Directory.Exists(tempOutDir))
            {
                try { Directory.Delete(tempOutDir, true); } catch { }
            }
            throw;
        }
    }

    public CoreAnalysisOutput BuildFromArtifacts(string artifactsDirectory)
    {
        if (string.IsNullOrWhiteSpace(artifactsDirectory) || !Directory.Exists(artifactsDirectory))
        {
            throw new DirectoryNotFoundException($"Artifacts directory not found: {artifactsDirectory}");
        }

        string fullPath = Path.GetFullPath(artifactsDirectory);
        var analysisEngine = Bootstrapper.Initialize(_loggerFactory);
        var pipelineLogger = _loggerFactory.CreateLogger<PipelineControlUnit>();
        var pipeline = new PipelineControlUnit(analysisEngine, pipelineLogger);

        int scannedFiles = Directory.GetFiles(fullPath, "*.toml", SearchOption.AllDirectories).Length;
        var graph = pipeline.BuildAndStoreGraph(fullPath);

        Dictionary<int, float> predictions = new();
        try
        {
            if (graph.Nodes.Count > 0)
            {
                predictions = pipeline.AnalyzeSmells();
            }
        }
        catch
        {
        }

        return new CoreAnalysisOutput(graph, predictions, scannedFiles, fullPath, fullPath);
    }
}
