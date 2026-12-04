using System;
using System.Collections.Generic;
using System.Linq;
using ArchDiver.Core.Models;
using ArchDiver.Parser.Abstractions;
using Microsoft.Extensions.Logging;

namespace ArchDiver.Parser.Parsing;

public class ComponentLevelExtractor(ILanguageProvider provider, ILoggerFactory loggerFactory)
{
    private static readonly HashSet<string> DecisionPointNodeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "if_statement",
        "elif_clause",
        "if_clause",
        "conditional_expression",
        "ternary_expression",
        "while_statement",
        "do_statement",
        "for_statement",
        "foreach_statement",
        "for_each_statement",
        "enhanced_for_statement",
        "switch_section",
        "switch_expression_arm",
        "switch_block_statement_group",
        "switch_rule",
        "case_clause",
        "catch_clause",
        "except_clause"
    };

    private readonly ILanguageProvider _provider = provider;
    private readonly ILoggerFactory _loggerFactory = loggerFactory;

    public ComponentResult Extract(AstNode classNode)
    {
        var result = new ComponentResult();
        var fields = new HashSet<string>();
        var methodsWithNodes = new List<(MethodResult Result, AstNode Node)>();

        ExtractMembers(classNode, result, fields, methodsWithNodes);

        var lcomCalc = new LcomCalculator(_provider, _loggerFactory.CreateLogger<LcomCalculator>());
        var methodFieldUsages = new List<HashSet<string>>();
        var fieldList = fields.ToList();
        result.Attribute = fieldList;

        foreach (var (methodResult, methodNode) in methodsWithNodes)
        {
            var usedFields = lcomCalc.GetUsedFields(methodNode, fieldList);
            methodFieldUsages.Add(usedFields);
            methodResult.Lcom = lcomCalc.CalculateMethodLcom(methodResult.Name, usedFields, fieldList.Count);
        }

        result.Lcom = lcomCalc.CalculateClassLcom(result.Name, methodFieldUsages, fieldList.Count);

        return result;
    }

    private void ExtractMembers(AstNode node, ComponentResult component, HashSet<string> fields, List<(MethodResult Result, AstNode Node)> methodsWithNodes)
    {
        if (string.IsNullOrEmpty(component.Name) && IsType(node, "Class"))
        {
            component.Name = GetNamedChildText(node, "name") ?? "UnnamedComponent";
        }

        bool isMethod = IsType(node, "Method");
        if (isMethod)
        {
            string methodName = GetNamedChildText(node, "name") ?? "UnknownMethod";
            int loc = Math.Max(1, node.Range.End.Line - node.Range.Start.Line + 1);

            string access = "Public";
            if (methodName.StartsWith("_"))
            {
                access = "Private";
            }
            else
            {
                foreach (var child in node.Children)
                {
                    if (child.Type.Contains("modifier", StringComparison.OrdinalIgnoreCase))
                    {
                        if (child.Text.Contains("private", StringComparison.OrdinalIgnoreCase)) access = "Private";
                        else if (child.Text.Contains("protected", StringComparison.OrdinalIgnoreCase)) access = "Protected";
                        else if (child.Text.Contains("internal", StringComparison.OrdinalIgnoreCase)) access = "Internal";
                    }
                }
            }

            var paramList = new List<string>();
            ExtractParameters(node, paramList);

            int cc = CountDecisionPoints(node) + 1;
            int uniqueIds = CountUniqueIdentifiers(node);

            var method = new MethodResult
            {
                Name = methodName,
                Params = paramList,
                LinesOfCode = loc,
                CyclomaticComplexity = cc,
                AccessLevel = access,
                UniqueLocalIdentifiers = Math.Max(paramList.Count, uniqueIds)
            };
            component.Methods.Add(method);
            methodsWithNodes.Add((method, node));
        }

        if (_provider.LanguageId == "Python")
        {
            ExtractPythonFields(node, fields);
        }
        else if (IsType(node, "Field"))
        {
            string? name = GetNamedChildText(node, "name");
            if (name != null)
            {
                fields.Add(name);
            }
        }

        foreach (var child in node.Children)
        {
            if (isMethod)
            {
                if (_provider.LanguageId == "Python")
                {
                    ExtractPythonFieldsRecursive(child, fields);
                }
                continue;
            }
            ExtractMembers(child, component, fields, methodsWithNodes);
        }
    }

    private static void ExtractParameters(AstNode methodNode, List<string> paramList)
    {
        var paramContainer = methodNode.Children.FirstOrDefault(c =>
            c.Type.Equals("parameters", StringComparison.OrdinalIgnoreCase) ||
            c.Type.Equals("parameter_list", StringComparison.OrdinalIgnoreCase) ||
            c.Type.EndsWith("_parameters", StringComparison.OrdinalIgnoreCase) ||
            c.Type.Contains("formal_parameter", StringComparison.OrdinalIgnoreCase));

        if (paramContainer != null)
        {
            CollectParamNames(paramContainer, paramList);
        }
    }

    private static void CollectParamNames(AstNode node, List<string> paramList)
    {
        foreach (var child in node.Children)
        {
            if (child.Type.Contains("identifier", StringComparison.OrdinalIgnoreCase) ||
                (child.Type.Contains("parameter", StringComparison.OrdinalIgnoreCase) && child.Children.Count == 0))
            {
                string text = child.Text.Trim();
                if (!string.IsNullOrWhiteSpace(text) &&
                    !paramList.Contains(text) &&
                    !text.Contains(",") &&
                    !text.StartsWith("(") &&
                    !text.EndsWith(")"))
                {
                    paramList.Add(text);
                }
            }
            else
            {
                CollectParamNames(child, paramList);
            }
        }
    }

    private static int CountDecisionPoints(AstNode node)
    {
        int count = DecisionPointNodeTypes.Contains(node.Type) ? 1 : 0;

        foreach (var child in node.Children)
        {
            count += CountDecisionPoints(child);
        }
        return count;
    }

    private static int CountUniqueIdentifiers(AstNode node)
    {
        var identifiers = new HashSet<string>();
        CollectIdentifiers(node, identifiers);
        return identifiers.Count;
    }

    private static void CollectIdentifiers(AstNode node, HashSet<string> identifiers)
    {
        string t = node.Type.ToLowerInvariant();
        if (t.Contains("identifier") || t == "name" || t.Contains("variable"))
        {
            if (!string.IsNullOrWhiteSpace(node.Text))
            {
                identifiers.Add(node.Text.Trim());
            }
        }

        foreach (var child in node.Children)
        {
            CollectIdentifiers(child, identifiers);
        }
    }

    private void ExtractPythonFieldsRecursive(AstNode node, HashSet<string> fields)
    {
        ExtractPythonFields(node, fields);
        foreach (var child in node.Children)
        {
            ExtractPythonFieldsRecursive(child, fields);
        }
    }

    private void ExtractPythonFields(AstNode node, HashSet<string> fields)
    {
        if (node.Type == "attribute")
        {
            var obj = node.Children.FirstOrDefault(c => c.FieldName == "object");
            if (obj?.Text == "self")
            {
                var attr = node.Children.FirstOrDefault(c => c.FieldName == "attribute");
                if (attr != null) fields.Add(attr.Text);
            }
        }
    }

    private string? GetNamedChildText(AstNode node, string fieldName)
    {
        foreach (var child in node.Children)
        {
            if (child.FieldName == fieldName) return child.Text;
        }

        foreach (var child in node.Children)
        {
            if (child.Type.Contains("declaration") || child.Type.Contains("declarator") || child.Type.Contains("designation") || child.Type == "variable_declaration")
            {
                var nested = GetNamedChildText(child, fieldName);
                if (nested != null) return nested;
            }
        }

        return null;
    }

    private bool IsType(AstNode node, string concept)
    {
        if (_provider.NodeBindings.TryGetValue(concept, out var types))
        {
            return types.Contains(node.Type);
        }
        return false;
    }
}
