using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ArchDiver.Core.Abstractions;
using ArchDiver.Core.Models;
using Tomlyn;
using Tomlyn.Model;

namespace ArchDiver.Core.Infrastructure;

public class TomlExporter : IExporter
{
    public void Export(FileAnalysisResult result, string outputDir)
    {
        Export(result, outputDir, null);
    }

    /// <summary>
    /// Exports the analysis results to TOML files.
    /// </summary>
    /// <param name="result">The analysis result.</param>
    /// <param name="outputDir">The directory to save files in.</param>
    /// <param name="namePrefix">Optional prefix for the filenames (e.g. the source filename without extension).</param>
    public void Export(FileAnalysisResult result, string outputDir, string? namePrefix = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            throw new ArgumentException("Output directory cannot be empty.", nameof(outputDir));
        }

        Directory.CreateDirectory(outputDir);

        if (result.Components.Count == 0)
        {
            if (string.IsNullOrWhiteSpace(namePrefix))
            {
                return;
            }

            var fallbackComp = new ComponentResult
            {
                Name = namePrefix,
                Attribute = [],
                Methods = []
            };
            string fallbackPath = Path.Combine(outputDir, $"{namePrefix}.toml");
            ExportComponent(fallbackComp, result.Imports, fallbackPath);
            return;
        }

        foreach (var comp in result.Components)
        {
            string baseName = string.IsNullOrWhiteSpace(comp.Name) || comp.Name == "UnnamedComponent"
                ? (string.IsNullOrWhiteSpace(namePrefix) ? "unnamed_component" : namePrefix)
                : comp.Name;

            // If we have a prefix and it differs from the component name, use [Prefix].[ComponentName]
            // to prevent filename collisions (e.g., multiple Python files emitting GlobalModule).
            string fileName = (string.IsNullOrWhiteSpace(namePrefix) || string.Equals(namePrefix, baseName, StringComparison.OrdinalIgnoreCase))
                ? baseName
                : $"{namePrefix}.{baseName}";

            string componentPath = Path.Combine(outputDir, $"{fileName}.toml");
            ExportComponent(comp, result.Imports, componentPath);
        }
    }

    private static void ExportComponent(ComponentResult component, List<string> imports, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputPath));
        }

        var options = new TomlSerializerOptions
        {
            WriteIndented = true,
            IndentSize = 4,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        var root = CreateTomlModel(component, imports);
        string tomlString = TomlSerializer.Serialize(root, options);

        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(outputPath, tomlString);
    }

    private static TomlTable CreateTomlModel(ComponentResult comp, List<string> imports)
    {
        var root = new TomlTable
        {
            ["name"] = comp.Name,
            ["lcom"] = Math.Round(comp.Lcom, 2)
        };

        var attrArray = new TomlArray();
        foreach (var a in comp.Attribute) attrArray.Add(a);
        root["attribute"] = attrArray;

        root["num_methods"] = comp.NumMethods;

        var methods = new TomlTableArray();
        foreach (var m in comp.Methods)
        {
            var mTable = new TomlTable
            {
                ["name"] = m.Name,
                ["lcom"] = Math.Round(m.Lcom, 2),
                ["lines_of_code"] = m.LinesOfCode,
                ["cyclomatic_complexity"] = m.CyclomaticComplexity,
                ["access_level"] = m.AccessLevel,
                ["unique_identifiers"] = m.UniqueLocalIdentifiers
            };

            var pArray = new TomlArray();
            foreach (var p in m.Params) pArray.Add(p);
            mTable["params"] = pArray;

            methods.Add(mTable);
        }
        root["methods"] = methods;

        var importArray = new TomlArray();
        foreach (var i in imports) importArray.Add(i);
        root["imports"] = importArray;

        return root;
    }
}
