using System.Linq;
using ArchDiver.Parser.Abstractions;
using ArchDiver.Parser.Infrastructure;
using ArchDiver.Parser.Languages;
using ArchDiver.Parser.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ArchDiver.Tests;

/// <summary>
/// Domain Use Case Test Suite for Multi-Language AST Parsing and Method Metric Extraction.
/// </summary>
public class ParserDeepTests
{
    private readonly ILanguageRegistry _registry;

    public ParserDeepTests()
    {
        _registry = new LanguageRegistry();
        _registry.Register(new CSharpLanguageProvider());
        _registry.Register(new PythonLanguageProvider());
        _registry.Register(new JavaLanguageProvider());
    }

    [Fact]
    public void UseCase_ParseCSharpCodebase_ExtractsComponentsAndMethodMetrics()
    {
        // Given C# source code defining a component with fields and methods
        var engine = new ParserEngine(_registry, NullLoggerFactory.Instance);
        var sourceCode = @"
using System;
namespace Test {
    class PaymentGateway {
        private int _transactionCounter;
        public void AuthorizePayment() { _transactionCounter = 1; }
        public void CaptureFunds() { Console.WriteLine(_transactionCounter); }
    }
}";
        // When parsing the C# file
        var result = engine.Analyze(sourceCode, "PaymentGateway.cs");

        // The parser extracts the component and accurate member metrics
        Assert.Single(result.Components);
        var comp = result.Components[0];
        Assert.Equal("PaymentGateway", comp.Name);
        Assert.Contains("AuthorizePayment", comp.Methods.Select(m => m.Name));
        Assert.Contains("CaptureFunds", comp.Methods.Select(m => m.Name));
        Assert.Contains("_transactionCounter", comp.Attribute);

        // Real method metrics are computed from AST structure
        Assert.All(comp.Methods, m =>
        {
            Assert.True(m.LinesOfCode >= 1);
            Assert.True(m.CyclomaticComplexity >= 1);
            Assert.Equal("Public", m.AccessLevel);
        });
    }

    [Fact]
    public void UseCase_ParsePythonCodebase_ExtractsModuleComponentsAndDecisionComplexity()
    {
        // Given Python source code defining a module with private and public functions and control branches
        var engine = new ParserEngine(_registry, NullLoggerFactory.Instance);
        var sourceCode = @"
def _compute_digest(raw_bytes, salt):
    if raw_bytes is not None:
        return raw_bytes + salt
    return salt

def verify_token():
    pass
";
        // When analyzing the Python module
        var result = engine.Analyze(sourceCode, "security_module.py");

        // The parser extracts the global module component and its functions
        Assert.Single(result.Components);
        var comp = result.Components[0];
        Assert.Equal("GlobalModule", comp.Name);
        Assert.Equal(2, comp.Methods.Count);

        // AST metrics correctly reflect access levels, line spans, parameters, and decision branch complexity
        var digestFunc = comp.Methods.First(m => m.Name == "_compute_digest");
        Assert.Equal("Private", digestFunc.AccessLevel);
        Assert.True(digestFunc.LinesOfCode >= 3);
        Assert.True(digestFunc.CyclomaticComplexity >= 2); // 'if' statement adds decision branch
        Assert.Equal(2, digestFunc.Params.Count);

        var verifyFunc = comp.Methods.First(m => m.Name == "verify_token");
        Assert.Equal("Public", verifyFunc.AccessLevel);
    }
}
