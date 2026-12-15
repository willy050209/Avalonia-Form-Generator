// filepath: tools/AFG.CrossPlatformVerifier/Program.cs
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using AFG.Core.Enums;

namespace AFG.CrossPlatformVerifier;

public sealed record EnvironmentSnapshot(
    string OsDescription,
    string OsArchitecture,
    string ProcessArchitecture,
    string DotNetVersion,
    bool IsVectorHardwareAccelerated,
    int VectorByteSize,
    DateTimeOffset TimestampUtc);

public sealed record CombinationVerificationReport(
    string Language,
    string ArchitectureMode,
    string FixturePath,
    bool BuildPassed,
    string? NativeBuildMethod,
    string? BuildError,
    bool RuntimePassed,
    string? RuntimeError,
    double DeserializeMs,
    double ValidateMs,
    double ExportMs,
    double DotnetBuildMs,
    double CppBuildMs,
    double HarnessBuildMs,
    double HarnessRunMs,
    List<RuntimeCheckItem> RuntimeChecks);

public sealed record FullVerificationReport(
    EnvironmentSnapshot Environment,
    int TotalCombinations,
    int PassedCombinations,
    List<CombinationVerificationReport> Results);

public static class Program
{
    private static readonly JsonSerializerOptions s_jsonWriteOptions = new() { WriteIndented = true };
    public static async Task<int> Main(string[] args)
    {
        var repoRoot = FindRepoRoot(Directory.GetCurrentDirectory());
        var outputReportPath = Path.Combine(repoRoot, "artifacts", $"report-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}.json");
        string? filter = null;
        string? customWorkRoot = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--output" && i + 1 < args.Length)
            {
                outputReportPath = Path.GetFullPath(args[++i]);
            }
            else if (args[i] == "--filter" && i + 1 < args.Length)
            {
                filter = args[++i];
            }
            else if (args[i] == "--work-dir" && i + 1 < args.Length)
            {
                customWorkRoot = Path.GetFullPath(args[++i]);
            }
        }

        var fixturesDir = Path.Combine(repoRoot, "tests", "fixtures", "cross-platform");
        var workRoot = customWorkRoot ?? Path.Combine(Path.GetTempPath(), "afg_cross_platform_verify");
        Directory.CreateDirectory(workRoot);

        Console.WriteLine($"[AFG Verifier] RepoRoot: {repoRoot}");
        Console.WriteLine($"[AFG Verifier] OS: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        Console.WriteLine($"[AFG Verifier] .NET: {RuntimeInformation.FrameworkDescription} | Vector.IsHardwareAccelerated={Vector.IsHardwareAccelerated} (Vector<byte>.Count={Vector<byte>.Count})");

        var fixtures = await AllControlsDocumentFactory.GenerateAllFixturesAsync(fixturesDir);
        Console.WriteLine($"[AFG Verifier] Generated {fixtures.Count} .afg.json fixtures in {fixturesDir}");

        var reports = new List<CombinationVerificationReport>();

        foreach (var (lang, mode, fixturePath) in fixtures)
        {
            var comboName = $"{lang}_{mode}";
            if (!string.IsNullOrWhiteSpace(filter) &&
                !comboName.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Console.WriteLine();
            Console.WriteLine($"=== Verifying [{comboName}] ===");

            var buildOutcome = await ExportAndBuildPipeline.ExecuteAsync(fixturePath, workRoot);
            if (!buildOutcome.Success)
            {
                Console.WriteLine($"[FAIL-BUILD] {comboName}: {buildOutcome.ErrorMessage}");
                reports.Add(new CombinationVerificationReport(
                    lang.ToString(),
                    mode.ToString(),
                    Path.GetRelativePath(repoRoot, fixturePath).Replace('\\', '/'),
                    false,
                    buildOutcome.NativeBuildMethod,
                    buildOutcome.ErrorMessage,
                    false,
                    "Skipped due to build failure",
                    buildOutcome.DeserializeMs,
                    buildOutcome.ValidateMs,
                    buildOutcome.ExportMs,
                    buildOutcome.DotnetBuildMs,
                    buildOutcome.CppBuildMs,
                    0,
                    0,
                    []));
                continue;
            }

            Console.WriteLine($"[PASS-BUILD] {comboName}: dotnet={buildOutcome.DotnetBuildMs:F0}ms, cpp({buildOutcome.NativeBuildMethod})={buildOutcome.CppBuildMs:F0}ms");

            var runtimeOutcome = await HeadlessRuntimeHarnessGenerator.RunAsync(buildOutcome);
            if (!runtimeOutcome.Success)
            {
                Console.WriteLine($"[FAIL-RUNTIME] {comboName}: {runtimeOutcome.ErrorMessage}");
            }
            else
            {
                Console.WriteLine($"[PASS-RUNTIME] {comboName}: {runtimeOutcome.Checks.Count} checks passed (run={runtimeOutcome.RunMs:F0}ms)");
            }

            reports.Add(new CombinationVerificationReport(
                lang.ToString(),
                mode.ToString(),
                Path.GetRelativePath(repoRoot, fixturePath).Replace('\\', '/'),
                true,
                buildOutcome.NativeBuildMethod,
                null,
                runtimeOutcome.Success,
                runtimeOutcome.ErrorMessage,
                buildOutcome.DeserializeMs,
                buildOutcome.ValidateMs,
                buildOutcome.ExportMs,
                buildOutcome.DotnetBuildMs,
                buildOutcome.CppBuildMs,
                runtimeOutcome.BuildMs,
                runtimeOutcome.RunMs,
                runtimeOutcome.Checks));
        }

        var passedCount = reports.Count(r => r.BuildPassed && r.RuntimePassed);
        var fullReport = new FullVerificationReport(
            new EnvironmentSnapshot(
                RuntimeInformation.OSDescription,
                RuntimeInformation.OSArchitecture.ToString(),
                RuntimeInformation.ProcessArchitecture.ToString(),
                RuntimeInformation.FrameworkDescription,
                Vector.IsHardwareAccelerated,
                Vector<byte>.Count,
                DateTimeOffset.UtcNow),
            reports.Count,
            passedCount,
            reports);

        var outDir = Path.GetDirectoryName(outputReportPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        var reportJson = JsonSerializer.Serialize(fullReport, s_jsonWriteOptions);
        await File.WriteAllTextAsync(outputReportPath, reportJson);

        Console.WriteLine();
        Console.WriteLine($"=== Summary: {passedCount}/{reports.Count} combinations PASSED ===");
        Console.WriteLine($"Report saved to: {outputReportPath}");

        return passedCount == reports.Count && reports.Count > 0 ? 0 : 1;
    }

    private static string FindRepoRoot(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AvaloniaFormGenerator.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return startDir;
    }
}
