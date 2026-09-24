using System;
using System.IO;
using ArchDiver.Core.Models;
using Tomlyn;
using Tomlyn.Model;

namespace ArchDiver.Core.Infrastructure;

public class TomlExporter
{
    public void Export(FileAnalysisResult result, string outputDir, string fileNameWithoutExtension)
    {
        Directory.CreateDirectory(outputDir);

        if (result.Components.Count == 0)
        {
            var fallbackComp = new ComponentResult
            {
                Name = fileNameWithoutExtension,
                Attribute = [],
                Methods = []
            };
            ExportComponent(fallbackComp, result.Imports, outputDir, fileNameWithoutExtension);
            return;
        }

        foreach (var comp in result.Components)
        {
            string compName = string.IsNullOrEmpty(comp.Name) || comp.Name == "UnnamedComponent"
                ? fileNameWithoutExtension
                : comp.Name;

            ExportComponent(comp, result.Imports, outputDir, compName);
        }
    }

    private static void ExportComponent(ComponentResult comp, List<string> imports, string outputDir, string baseName)
    {
        var model = CreateTomlModel(comp, imports);
        string tomlString = TomlSerializer.Serialize(model);
        string outputPath = Path.Combine(outputDir, $"{baseName}.toml");
        File.WriteAllText(outputPath, tomlString);
    }

    private static TomlTable CreateTomlModel(ComponentResult comp, List<string> imports)
    {
        var root = new TomlTable
        {
            ["name"] = comp.Name,
            ["lcom"] = Math.Round(comp.Lcom, 2)
        };

        var attrArray = new Tomlyn.Model.TomlArray();
        foreach (var a in comp.Attribute) attrArray.Add(a);
        root["attribute"] = attrArray;

        root["num_methods"] = comp.NumMethods;

        var methods = new Tomlyn.Model.TomlTableArray();
        foreach (var m in comp.Methods)
        {
            var mTable = new Tomlyn.Model.TomlTable
            {
                ["name"] = m.Name,
                ["lcom"] = Math.Round(m.Lcom, 2),
                ["lines_of_code"] = m.LinesOfCode,
                ["cyclomatic_complexity"] = m.CyclomaticComplexity,
                ["access_level"] = m.AccessLevel,
                ["unique_identifiers"] = m.UniqueLocalIdentifiers
            };

            var pArray = new Tomlyn.Model.TomlArray();
            foreach (var p in m.Params) pArray.Add(p);
            mTable["params"] = pArray;

            methods.Add(mTable);
        }
        root["methods"] = methods;

        var importArray = new Tomlyn.Model.TomlArray();
        foreach (var i in imports) importArray.Add(i);
        root["imports"] = importArray;

        return root;
    }
}
