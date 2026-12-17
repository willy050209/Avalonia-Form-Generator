using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Logic;
using AFG.Generators.Logic;
using AFG.Generators.Models;
using AFG.Generators.Roslyn;
using FluentAssertions;
using Microsoft.CodeAnalysis;

namespace AFG.Generators.Tests;

public class LogicAndRoslynCoverageTests
{
    private static LogicServiceDefinition BuildComprehensiveService(string name, TargetLanguage lang, bool empty = false)
    {
        if (empty)
        {
            return new LogicServiceDefinition { ServiceName = name, Namespace = "", Language = lang, Functions = [] };
        }

        string[] paramTypes = ["void", "int", "int32", "short", "int16", "long", "int64", "float", "single", "double", "decimal", "bool", "boolean", "string", "byte", "uint8", "byte[]", "datetime", "guid", "CustomHandle", ""];
        var functions = new List<LogicFunctionDefinition>
        {
            new()
            {
                Name = "VoidSync",
                ReturnType = "void",
                IsAsync = false,
                Description = "Sync void fn",
                Parameters = [new FunctionParameter { Name = "count", Type = "int", DefaultValue = "1", Description = "Item count" }, new FunctionParameter { Name = "raw", Type = "" }]
            },
            new()
            {
                Name = "VoidAsync",
                ReturnType = "void",
                IsAsync = true,
                Parameters = [new FunctionParameter { Name = "flag", Type = "bool", DefaultValue = "false" }]
            },
            new()
            {
                Name = "CustomImplAsync",
                ReturnType = "double",
                IsAsync = true,
                CustomImplementation = "// custom body line 1\n// line 2",
                Parameters = [new FunctionParameter { Name = "buf", Type = "byte[]" }]
            },
            new()
            {
                Name = "CustomImplVoid",
                ReturnType = "void",
                IsAsync = false,
                CustomImplementation = "// inline void"
            }
        };

        for (int i = 0; i < paramTypes.Length; i++)
        {
            functions.Add(new LogicFunctionDefinition
            {
                Name = $"Ret_{i}Async",
                ReturnType = paramTypes[i],
                IsAsync = i % 2 == 1,
                Parameters = [new FunctionParameter { Name = $"p{i}", Type = paramTypes[i], DefaultValue = i % 3 == 0 ? "0" : null }]
            });
        }

        return new LogicServiceDefinition
        {
            ServiceName = name,
            Namespace = "TestApp.Logic",
            Language = lang,
            Description = "Comprehensive logic test service",
            Functions = functions.ToImmutableList()
        };
    }

    [Fact]
    public void LogicGenerators_CSharpVBFSAndCppBridges_ShouldCoverAllTypesAndModes()
    {
        var csSvc = BuildComprehensiveService("CsCalc", TargetLanguage.CSharp);
        var (csIface, csImpl) = CSharpLogicGenerator.Generate(csSvc);
        csIface.Content.Should().Contain("interface ICsCalc");
        csImpl.Content.Should().Contain("class CsCalc : ICsCalc");
        CSharpLogicGenerator.Generate(BuildComprehensiveService("EmptyCs", TargetLanguage.CSharp, true)).ImplementationFile.Content.Should().NotBeEmpty();

        var vbSvc = BuildComprehensiveService("VbCalc", TargetLanguage.VisualBasic);
        var (vbIface, vbImpl) = VisualBasicLogicGenerator.Generate(vbSvc);
        vbIface.Content.Should().Contain("Interface IVbCalc");
        vbImpl.Content.Should().Contain("Implements IVbCalc");
        VisualBasicLogicGenerator.Generate(BuildComprehensiveService("EmptyVb", TargetLanguage.VisualBasic, true)).ImplementationFile.Content.Should().NotBeEmpty();

        var fsSvc = BuildComprehensiveService("FsCalc", TargetLanguage.FSharp);
        FSharpLogicGenerator.Generate(fsSvc, interfaceOnly: true).Content.Should().Contain("type IFsCalc =");
        FSharpLogicGenerator.Generate(fsSvc, interfaceOnly: false).Content.Should().Contain("type FsCalc() =");
        FSharpLogicGenerator.Generate(BuildComprehensiveService("EmptyFs", TargetLanguage.FSharp, true), false).Content.Should().Contain("interface end");

        var cppSvc = BuildComprehensiveService("NativeMath", TargetLanguage.Cpp);
        var (hFile, cppFile, cmakeFile) = CppLogicGenerator.GenerateNative(cppSvc, "NativeMath");
        hFile.Content.Should().Contain("AFG_API");
        cppFile.Content.Should().Contain("#include \"NativeMath.h\"");
        cmakeFile.Content.Should().Contain("add_library(NativeMath SHARED NativeMath.cpp)");

        var csBridge = CppLogicGenerator.GenerateCSharpBridge(cppSvc, "NativeMath");
        csBridge.Content.Should().Contain("NativeMathNativeBridge");
        var fsBridge = CppLogicGenerator.GenerateFSharpBridge(cppSvc, "NativeMath");
        fsBridge.Content.Should().Contain("NativeMathNativeBridge");
        var vbBridge = CppLogicGenerator.GenerateVisualBasicBridge(cppSvc, "NativeMath");
        vbBridge.Content.Should().Contain("NativeMathNativeBridge");

        var emptyCpp = BuildComprehensiveService("EmptyNative", TargetLanguage.Cpp, true);
        CppLogicGenerator.GenerateCSharpBridge(emptyCpp, "Empty").Content.Should().Contain("App.Services");
        CppLogicGenerator.GenerateFSharpBridge(emptyCpp, "Empty").Content.Should().Contain("App.Services");
        CppLogicGenerator.GenerateVisualBasicBridge(emptyCpp, "Empty").Content.Should().Contain("App.Services");
    }

    [Fact]
    public async Task RoslynAndSanitizerAndModels_ShouldCoverAllBranches()
    {
        CSharpSyntaxSanitizer.EscapeStringLiteral(null, includeQuotes: true).Should().Be("\"\"");
        CSharpSyntaxSanitizer.EscapeStringLiteral(null, includeQuotes: false).Should().BeEmpty();
        CSharpSyntaxSanitizer.EscapeStringLiteral("a\"b\nc", includeQuotes: true).Should().StartWith("\"");
        CSharpSyntaxSanitizer.EscapeStringLiteral("plain", includeQuotes: false).Should().Be("plain");

        CSharpSyntaxSanitizer.IsKeyword("").Should().BeFalse();
        CSharpSyntaxSanitizer.IsKeyword("class").Should().BeTrue();
        foreach (var kw in new[] { "var", "yield", "record", "init", "file", "scoped" })
        {
            CSharpSyntaxSanitizer.IsKeyword(kw).Should().BeTrue();
            CSharpSyntaxSanitizer.EscapeIdentifier(kw).Should().Be($"@{kw}");
        }
        CSharpSyntaxSanitizer.EscapeIdentifier("").Should().Be("value");
        CSharpSyntaxSanitizer.SanitizeIdentifier("").Should().Be("Item");
        CSharpSyntaxSanitizer.SanitizeIdentifier("9abc-xyz").Should().Be("_9abc_xyz");

        RoslynCodeFormatter.Format("").Should().Be("");
        RoslynCodeFormatter.Format("public class A{int x;}").Should().Contain(Environment.NewLine);
        RoslynCodeFormatter.Format("  class B\n  { }  ").Should().Be("class B\n  { }");

        var compiler = new RoslynCompilerService();
        compiler.FormatCode("class C{}").Should().Contain("class C");
        var ok = await compiler.CompileInMemoryAsync([new GeneratedSourceFile("Ok.cs", "public class Ok { public int X => 1; }", SourceFileType.Service)]);
        ok.IsSuccess.Should().BeTrue();
        ok.AssemblyBytes.Should().NotBeNullOrEmpty();

        var fail = await compiler.CompileInMemoryAsync([new GeneratedSourceFile("Bad.cs", "public class Bad { int x = ; }", SourceFileType.Service)]);
        fail.IsSuccess.Should().BeFalse();
        fail.Diagnostics.Should().NotBeEmpty();

        RoslynCompilerService.CheckSyntaxDiagnostics("class Bad {").Should().NotBeEmpty();

        var genFail = GenerationResult.Failure(["err"]);
        genFail.IsSuccess.Should().BeFalse();
        genFail.Errors.Should().ContainSingle("err");
        GenerationResult.Success([]).IsSuccess.Should().BeTrue();
        var compFail = CompilationResult.Failed([new RoslynDiagnosticItem("ID", "Msg", DiagnosticSeverity.Error, 1, 1)]);
        compFail.IsSuccess.Should().BeFalse();
        compFail.Diagnostics.Should().ContainSingle();

        // Code-behind FormCodeGenerator branch
        var doc = new FormDocument { TargetLanguage = TargetLanguage.CSharp, ArchitectureMode = ArchitectureMode.CodeBehind };
        new FormCodeGenerator().GenerateAll(doc).IsSuccess.Should().BeTrue();
    }
}
