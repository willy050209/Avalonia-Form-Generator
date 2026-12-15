// filepath: tools/AFG.CrossPlatformVerifier/ExportAndBuildPipeline.cs
using System.Diagnostics;
using System.Text;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Serialization;
using AFG.Core.Validation;
using AFG.Generators.ProjectExport;

namespace AFG.CrossPlatformVerifier;

public sealed record ProcessRunResult(int ExitCode, string StdOut, string StdErr, double ElapsedMs);

public sealed record ExportBuildOutcome(
    bool Success,
    FormDocument? Document,
    string ExportDir,
    string SharedProjectPath,
    string BaseProjectName,
    string? NativeLibraryPath,
    string? NativeBuildMethod,
    string? ErrorMessage,
    double DeserializeMs,
    double ValidateMs,
    double ExportMs,
    double DotnetBuildMs,
    double CppBuildMs);

/// <summary>
/// 執行標準 .afg.json 載入 -> AST 驗證 -> 專案匯出 -> .NET 方案編譯 -> 原生 C++ 函式庫建置管線。
/// </summary>
public static class ExportAndBuildPipeline
{
    public static async Task<ExportBuildOutcome> ExecuteAsync(string afgJsonPath, string workRoot)
    {
        var sw = Stopwatch.StartNew();
        FormDocument doc;
        try
        {
            var json = await File.ReadAllTextAsync(afgJsonPath);
            doc = AfgSerializer.DeserializeDocument(json);
        }
        catch (Exception ex)
        {
            return new ExportBuildOutcome(false, null, "", "", "", null, null, $"Deserialize failed: {ex.Message}", sw.Elapsed.TotalMilliseconds, 0, 0, 0, 0);
        }
        var deserializeMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        var validation = AstValidator.ValidateDocument(doc);
        var validateMs = sw.Elapsed.TotalMilliseconds;
        if (!validation.IsValid)
        {
            var errs = string.Join("; ", validation.Errors.Select(e => $"{e.ErrorCode}: {e.Message}"));
            return new ExportBuildOutcome(false, doc, "", "", "", null, null, $"AST validation failed: {errs}", deserializeMs, validateMs, 0, 0, 0);
        }

        var baseName = ProjectExportService.SanitizeProjectName(doc.ProjectName);
        var exportDir = Path.Combine(workRoot, baseName);
        if (Directory.Exists(exportDir))
        {
            Directory.Delete(exportDir, recursive: true);
        }
        Directory.CreateDirectory(exportDir);

        sw.Restart();
        var exporter = new ProjectExportService();
        await exporter.ExportToFolderAsync(doc, exportDir, new ProjectExportOptions(IncludeMobileProject: false, IncludeLicense: false));
        var exportMs = sw.Elapsed.TotalMilliseconds;

        var slnxPath = Path.Combine(exportDir, $"{baseName}.slnx");
        var sharedExt = doc.TargetLanguage switch
        {
            TargetLanguage.FSharp => ".fsproj",
            TargetLanguage.VisualBasic => ".vbproj",
            _ => ".csproj"
        };
        var sharedProjPath = Path.Combine(exportDir, "src", $"{baseName}.Shared", $"{baseName}.Shared{sharedExt}");

        sw.Restart();
        var buildRes = await RunProcessAsync("dotnet", $"build \"{slnxPath}\" -c Release --nologo", exportDir, timeoutMs: 300_000);
        var dotnetBuildMs = sw.Elapsed.TotalMilliseconds;
        if (buildRes.ExitCode != 0)
        {
            return new ExportBuildOutcome(false, doc, exportDir, sharedProjPath, baseName, null, null,
                $"dotnet build failed (exit {buildRes.ExitCode}):\n{buildRes.StdOut}\n{buildRes.StdErr}",
                deserializeMs, validateMs, exportMs, dotnetBuildMs, 0);
        }

        sw.Restart();
        var cppDir = Path.Combine(exportDir, "src", $"{baseName}.Logic.Cpp");
        var (cppOk, nativeLibPath, nativeMethod, cppErr) = await BuildNativeCppLibraryAsync(cppDir, $"{baseName}.Logic.Cpp");
        var cppBuildMs = sw.Elapsed.TotalMilliseconds;
        if (!cppOk)
        {
            return new ExportBuildOutcome(false, doc, exportDir, sharedProjPath, baseName, null, nativeMethod,
                $"Native C++ build failed: {cppErr}",
                deserializeMs, validateMs, exportMs, dotnetBuildMs, cppBuildMs);
        }

        return new ExportBuildOutcome(
            true,
            doc,
            exportDir,
            sharedProjPath,
            baseName,
            nativeLibPath,
            nativeMethod,
            null,
            deserializeMs,
            validateMs,
            exportMs,
            dotnetBuildMs,
            cppBuildMs);
    }

    private static async Task<(bool Success, string? LibPath, string Method, string? Error)> BuildNativeCppLibraryAsync(string cppDir, string libName)
    {
        if (!Directory.Exists(cppDir))
        {
            return (false, null, "none", $"C++ directory not found: {cppDir}");
        }

        var cppFiles = Directory.GetFiles(cppDir, "*.cpp").Select(Path.GetFileName).ToList();
        if (cppFiles.Count == 0)
        {
            return (false, null, "none", $"No .cpp files found in {cppDir}");
        }

        if (OperatingSystem.IsWindows())
        {
            var vcvars = await FindVsVcVars64Async();
            if (vcvars is null)
            {
                return (false, null, "windows-msvc", "Visual Studio vcvars64.bat not found via vswhere.exe");
            }

            // 先嘗試 CMake，若 VS 未附帶 cmake 則自動降級使用 cl.exe
            var cmakeCheck = await RunProcessAsync("cmd.exe", $"/c \"\"{vcvars}\" >nul 2>&1 && where cmake\"", cppDir, 60_000);
            if (cmakeCheck.ExitCode == 0)
            {
                var cmakeBuild = await RunProcessAsync("cmd.exe",
                    $"/c \"\"{vcvars}\" >nul 2>&1 && cmake -S . -B build && cmake --build build --config Release\"",
                    cppDir, 180_000);
                if (cmakeBuild.ExitCode == 0)
                {
                    var dll = FindBuiltNativeLib(cppDir, libName, ".dll");
                    if (dll is not null)
                    {
                        return (true, dll, "windows-msvc-cmake", null);
                    }
                }
            }

            var sourcesArg = string.Join(" ", cppFiles.Select(f => $"\"{f}\""));
            var outDll = Path.Combine(cppDir, $"{libName}.dll");
            var clBuild = await RunProcessAsync("cmd.exe",
                $"/c \"\"{vcvars}\" >nul 2>&1 && cl.exe /LD /EHsc /std:c++17 /utf-8 /O2 {sourcesArg} /Fe:\"{outDll}\"\"",
                cppDir, 120_000);
            if (clBuild.ExitCode != 0)
            {
                return (false, null, "windows-msvc-cl", $"cl.exe failed:\n{clBuild.StdOut}\n{clBuild.StdErr}");
            }

            if (File.Exists(outDll))
            {
                return (true, outDll, "windows-msvc-cl", null);
            }
            return (false, null, "windows-msvc-cl", "DLL not produced after cl.exe");
        }
        else
        {
            var ext = OperatingSystem.IsMacOS() ? ".dylib" : ".so";
            var cmakeWhich = await RunProcessAsync("which", "cmake", cppDir, 15_000);
            if (cmakeWhich.ExitCode == 0)
            {
                var cmakeCfg = await RunProcessAsync("cmake", "-S . -B build -DCMAKE_BUILD_TYPE=Release", cppDir, 120_000);
                if (cmakeCfg.ExitCode == 0)
                {
                    var cmakeBuild = await RunProcessAsync("cmake", "--build build", cppDir, 120_000);
                    if (cmakeBuild.ExitCode == 0)
                    {
                        var so = FindBuiltNativeLib(cppDir, libName, ext);
                        if (so is not null)
                        {
                            return (true, so, "unix-cmake", null);
                        }
                    }
                }
            }

            var sourcesArg = string.Join(" ", cppFiles.Select(f => $"\"{f}\""));
            var outSo = Path.Combine(cppDir, $"{libName}{ext}");
            var gppRes = await RunProcessAsync("g++", $"-shared -fPIC -std=c++17 -O2 {sourcesArg} -o \"{outSo}\"", cppDir, 120_000);
            if (gppRes.ExitCode != 0)
            {
                return (false, null, "unix-g++", $"g++ failed:\n{gppRes.StdOut}\n{gppRes.StdErr}");
            }
            return File.Exists(outSo)
                ? (true, outSo, "unix-g++", null)
                : (false, null, "unix-g++", $"Shared library {outSo} not produced");
        }
    }

    private static string? FindBuiltNativeLib(string cppDir, string libName, string ext)
    {
        var candidates = Directory.GetFiles(cppDir, $"*{libName}*{ext}", SearchOption.AllDirectories)
            .OrderByDescending(p => p.Contains("Release", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return candidates.FirstOrDefault();
    }

    private static async Task<string?> FindVsVcVars64Async()
    {
        var progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var vswhere = Path.Combine(progFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(vswhere)) return null;

        var res = await RunProcessAsync(vswhere, "-prerelease -latest -property installationPath", Directory.GetCurrentDirectory(), 15_000);
        if (res.ExitCode != 0) return null;

        var installPath = res.StdOut.Trim().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(installPath)) return null;

        var vcvars = Path.Combine(installPath, "VC", "Auxiliary", "Build", "vcvars64.bat");
        return File.Exists(vcvars) ? vcvars : null;
    }

    public static async Task<ProcessRunResult> RunProcessAsync(string fileName, string arguments, string workingDirectory, int timeoutMs = 180_000)
    {
        var sw = Stopwatch.StartNew();
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        using var proc = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        proc.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            await proc.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            return new ProcessRunResult(-1, stdout.ToString(), $"Process timed out after {timeoutMs}ms\n{stderr}", sw.Elapsed.TotalMilliseconds);
        }

        return new ProcessRunResult(proc.ExitCode, stdout.ToString(), stderr.ToString(), sw.Elapsed.TotalMilliseconds);
    }
}
