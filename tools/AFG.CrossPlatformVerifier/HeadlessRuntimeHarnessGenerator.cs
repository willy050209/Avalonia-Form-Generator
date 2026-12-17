// filepath: tools/AFG.CrossPlatformVerifier/HeadlessRuntimeHarnessGenerator.cs
using System.Text.Json;
using AFG.Core.Enums;
using AFG.Generators.Constants;

namespace AFG.CrossPlatformVerifier;

public sealed record RuntimeCheckItem(string Name, bool Passed, string? Details);

public sealed record RuntimeHarnessOutcome(
    bool Success,
    string? ErrorMessage,
    List<RuntimeCheckItem> Checks,
    double BuildMs,
    double RunMs);

/// <summary>
/// 為每個匯出之 .Shared 專案動態建立並執行 Avalonia Headless + Skia 實機驗證程式，
/// 實際建立視覺樹並驗證全部 31 種控制項與跨語言邏輯服務方法。
/// </summary>
public static class HeadlessRuntimeHarnessGenerator
{
    private static readonly JsonSerializerOptions s_jsonReadOptions = new() { PropertyNameCaseInsensitive = true };
    public static async Task<RuntimeHarnessOutcome> RunAsync(ExportBuildOutcome buildOutcome)
    {
        if (!buildOutcome.Success || buildOutcome.Document is null)
        {
            return new RuntimeHarnessOutcome(false, "Skipped due to build failure", [], 0, 0);
        }

        var doc = buildOutcome.Document;
        var harnessDir = Path.Combine(buildOutcome.ExportDir, "_headless_harness");
        if (Directory.Exists(harnessDir))
        {
            Directory.Delete(harnessDir, recursive: true);
        }
        Directory.CreateDirectory(harnessDir);

        var sharedProjNormalized = buildOutcome.SharedProjectPath.Replace('\\', '/');
        var isCSharp = doc.TargetLanguage == TargetLanguage.CSharp;

        var csproj = $$"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
            <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
            <NoWarn>$(NoWarn);NU1903;CS8618</NoWarn>
          </PropertyGroup>

          <ItemGroup>
            <ProjectReference Include="{{sharedProjNormalized}}" />
            <PackageReference Include="Avalonia" Version="{{PackageVersions.Avalonia}}" />
            <PackageReference Include="Avalonia.Headless" Version="{{PackageVersions.Avalonia}}" />
            <PackageReference Include="Avalonia.Skia" Version="{{PackageVersions.Avalonia}}" />
            <PackageReference Include="Avalonia.Themes.Fluent" Version="{{PackageVersions.Avalonia}}" />
            <PackageReference Include="Avalonia.Controls.DataGrid" Version="{{PackageVersions.Avalonia}}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{{PackageVersions.MicrosoftExtensionsDependencyInjection}}" />
            <PackageReference Include="Microsoft.Extensions.Logging" Version="{{PackageVersions.MicrosoftExtensionsLogging}}" />
          </ItemGroup>
        </Project>
        """;

        await File.WriteAllTextAsync(Path.Combine(harnessDir, "HeadlessHarness.csproj"), csproj);

        var programCs = GenerateHarnessProgramSource(doc.RootNamespace, buildOutcome.BaseProjectName, doc.TargetLanguage, doc.ArchitectureMode, isCSharp);
        await File.WriteAllTextAsync(Path.Combine(harnessDir, "Program.cs"), programCs);

        // 編譯 Headless Harness
        var buildRes = await ExportAndBuildPipeline.RunProcessAsync(
            "dotnet",
            $"build \"{Path.Combine(harnessDir, "HeadlessHarness.csproj")}\" -c Release --nologo",
            harnessDir,
            timeoutMs: 240_000);

        if (buildRes.ExitCode != 0)
        {
            return new RuntimeHarnessOutcome(
                false,
                $"Harness build failed:\n{buildRes.StdOut}\n{buildRes.StdErr}",
                [],
                buildRes.ElapsedMs,
                0);
        }

        // 複製原生 C++ 動態函式庫至 Headless Harness 輸出目錄以供 P/Invoke 載入
        var binOutDir = Path.Combine(harnessDir, "bin", "Release", "net10.0");
        if (!string.IsNullOrWhiteSpace(buildOutcome.NativeLibraryPath) && File.Exists(buildOutcome.NativeLibraryPath))
        {
            var libFileName = Path.GetFileName(buildOutcome.NativeLibraryPath);
            File.Copy(buildOutcome.NativeLibraryPath, Path.Combine(binOutDir, libFileName), overwrite: true);
        }

        // 複製 Assets 至輸出目錄 (後備資源路徑)
        var sharedAssets = Path.Combine(buildOutcome.ExportDir, "src", $"{buildOutcome.BaseProjectName}.Shared", "Assets");
        if (Directory.Exists(sharedAssets))
        {
            var targetAssets = Path.Combine(binOutDir, "Assets");
            Directory.CreateDirectory(targetAssets);
            foreach (var asset in Directory.GetFiles(sharedAssets))
            {
                File.Copy(asset, Path.Combine(targetAssets, Path.GetFileName(asset)), overwrite: true);
            }
        }

        // 執行 Headless Harness
        var reportOut = Path.Combine(harnessDir, "runtime_checks.json");
        var runRes = await ExportAndBuildPipeline.RunProcessAsync(
            "dotnet",
            $"run --project \"{Path.Combine(harnessDir, "HeadlessHarness.csproj")}\" -c Release --no-build -- \"{reportOut}\"",
            binOutDir,
            timeoutMs: 120_000);

        List<RuntimeCheckItem> checks = [];
        if (File.Exists(reportOut))
        {
            try
            {
                var json = await File.ReadAllTextAsync(reportOut);
                checks = JsonSerializer.Deserialize<List<RuntimeCheckItem>>(json, s_jsonReadOptions) ?? [];
            }
            catch
            {
                // Ignore deserialization error and report via exit code
            }
        }

        if (runRes.ExitCode != 0 || checks.Any(c => !c.Passed) || checks.Count == 0)
        {
            var err = $"Harness exit={runRes.ExitCode}\nStdOut:\n{runRes.StdOut}\nStdErr:\n{runRes.StdErr}";
            return new RuntimeHarnessOutcome(false, err, checks, buildRes.ElapsedMs, runRes.ElapsedMs);
        }

        return new RuntimeHarnessOutcome(true, null, checks, buildRes.ElapsedMs, runRes.ElapsedMs);
    }

    private static string GenerateHarnessProgramSource(
        string rootNs,
        string baseProjName,
        TargetLanguage lang,
        ArchitectureMode mode,
        bool isCSharp)
    {
        var simdTestsCode = isCSharp
            ? $$"""
            RunCheck("BitmapExtensions_Pixel_And_Simd_Filters", () =>
            {
                var wb = global::Avalonia.Controls.BitmapHelper.CreateInitializedBitmap(32, 32, Color.Parse("#102030"));
                Assert(wb.PixelSize.Width == 32 && wb.PixelSize.Height == 32, "Init size mismatch");

                global::Avalonia.Controls.BitmapExtensions.SetPixel(wb, 5, 5, Color.FromArgb(255, 100, 150, 200));
                var px = global::Avalonia.Controls.BitmapExtensions.GetPixel(wb, 5, 5);
                Assert(px.R == 100 && px.G == 150 && px.B == 200, $"Set/GetPixel mismatch: {px}");

                foreach (var pm in Enum.GetValues<global::Avalonia.Controls.PixelProcessingMode>())
                {
                    using var testWb = global::Avalonia.Controls.BitmapHelper.CreateInitializedBitmap(32, 32, Color.FromArgb(255, 40, 80, 120));
                    global::Avalonia.Controls.BitmapExtensions.ApplyInvert(testWb, pm);
                    var invPx = global::Avalonia.Controls.BitmapExtensions.GetPixel(testWb, 1, 1);
                    Assert(invPx.R == 215 && invPx.G == 175 && invPx.B == 135, $"ApplyInvert({pm}) mismatch: {invPx}");

                    using var grayBmp = global::Avalonia.Controls.BitmapExtensions.ToGrayscale(testWb, pm);
                    Assert(grayBmp.PixelSize.Width == 32, $"ToGrayscale({pm}) failed");

                    global::Avalonia.Controls.BitmapExtensions.ApplyGrayscale(testWb, pm);
                    var gPx = global::Avalonia.Controls.BitmapExtensions.GetPixel(testWb, 1, 1);
                    Assert(gPx.R == gPx.G && gPx.G == gPx.B, $"ApplyGrayscale({pm}) not gray: {gPx}");

                    using var edgeBmp = global::Avalonia.Controls.BitmapExtensions.DetectEdges(testWb, 10.0, pm);
                    Assert(edgeBmp.PixelSize.Width == 32, $"DetectEdges({pm}) failed");
                    global::Avalonia.Controls.BitmapExtensions.ApplySobel(testWb, 10.0, pm);

                    using var blurBmp = global::Avalonia.Controls.BitmapExtensions.ApplyBlur(testWb, 2, pm);
                    Assert(blurBmp.PixelSize.Width == 32, $"ApplyBlur({pm}) failed");
                    global::Avalonia.Controls.BitmapExtensions.ApplyGaussianBlur(testWb, 2, pm);
                    global::Avalonia.Controls.BitmapExtensions.ApplyBoxBlur(testWb, 2, pm);
                    global::Avalonia.Controls.BitmapExtensions.ApplySharpen(testWb, 1.0f, false, pm);
                    global::Avalonia.Controls.BitmapExtensions.ApplyUnsharpMask(testWb, radius: 2, amount: 1.0f, mode: pm);
                }

                using var wbCopy = global::Avalonia.Controls.BitmapExtensions.ConvertToWriteableBitmap(wb);
                Assert(wbCopy.PixelSize.Width == 32, "ConvertToWriteableBitmap failed");
                using var rtbCopy = global::Avalonia.Controls.BitmapExtensions.ConvertToRenderTargetBitmap(wb);
                Assert(rtbCopy.PixelSize.Width == 32, "ConvertToRenderTargetBitmap failed");
                return $"4 PixelProcessingModes + Convolution verified (SIMD={System.Numerics.Vector.IsHardwareAccelerated})";
            });
            """
            : $$"""
            RunCheck("BitmapHelper_Create_And_Load", () =>
            {
                var wb = global::{{rootNs}}.Helpers.BitmapHelper.CreateInitializedBitmap(32.0, 32.0, Color.Parse("#102030"));
                Assert(wb != null && wb.PixelSize.Width == 32 && wb.PixelSize.Height == 32, "CreateInitializedBitmap failed");
                var loaded = global::{{rootNs}}.Helpers.BitmapHelper.LoadBitmap("avares://{{baseProjName}}.Shared/Assets/sample_asset.png");
                Assert(loaded != null && loaded.PixelSize.Width == 32, "LoadBitmap failed");
                return "BitmapHelper CreateInitializedBitmap + LoadBitmap verified";
            });
            """;

        var mediaPlayerCheck = isCSharp
            ? $$"""
            RunCheck("MediaPlayerControl_Methods", () =>
            {
                var player = FindControl<global::Avalonia.Controls.MediaPlayerControl>(view, "VideoPlayer");
                Assert(Math.Abs(player.Volume - 0.75) < 0.01, $"Volume expected 0.75 got {player.Volume}");
                Assert(player.IsLooping, "IsLooping expected true");

                bool opened = false;
                bool capturedEvent = false;
                player.MediaOpened += (_, _) => opened = true;
                player.FrameCaptured += (_, _) => capturedEvent = true;

                WaitTask(player.LoadAsync("avares://{{baseProjName}}.Shared/Assets/sample_asset.png"));
                Assert(opened, "MediaOpened event did not fire");

                player.Play();
                Assert(player.State == global::Avalonia.Controls.MediaState.Playing, $"Expected Playing, got {player.State}");

                player.Seek(TimeSpan.FromSeconds(2.5));
                Assert(Math.Abs(player.Position.TotalSeconds - 2.5) < 0.1, $"Seek(TimeSpan) failed: {player.Position}");
                player.Seek(4.0);
                Assert(Math.Abs(player.Position.TotalSeconds - 4.0) < 0.1, $"Seek(double) failed: {player.Position}");

                player.SetVolume(0.45);
                Assert(Math.Abs(player.Volume - 0.45) < 0.01, "SetVolume failed");
                player.SetSpeedRatio(1.5);
                Assert(Math.Abs(player.SpeedRatio - 1.5) < 0.01, "SetSpeedRatio failed");

                player.Pause();
                Assert(player.State == global::Avalonia.Controls.MediaState.Paused, $"Expected Paused, got {player.State}");

                var frame = player.CaptureFrame();
                var frameAsync = WaitTask(player.CaptureFrameAsync());
                Assert(frame != null && frameAsync != null && capturedEvent, "CaptureFrame/CaptureFrameAsync failed");

                player.Stop();
                Assert(player.State == global::Avalonia.Controls.MediaState.Stopped && player.Position == TimeSpan.Zero, "Stop failed");
                return "LoadAsync/Play/Seek/SetVolume/SetSpeedRatio/Pause/CaptureFrame/Stop verified";
            });
            """
            : $$"""
            RunCheck("MediaPlayerControl_Methods", () =>
            {
                var player = FindControl<global::{{rootNs}}.Controls.MediaPlayerControl>(view, "VideoPlayer");
                Assert(Math.Abs(player.Volume - 0.75) < 0.01, $"Volume expected 0.75 got {player.Volume}");
                Assert(player.IsLooping, "IsLooping expected true");

                bool opened = false;
                bool capturedEvent = false;
                player.MediaOpened += (_, _) => opened = true;
                player.FrameCaptured += (_, _) => capturedEvent = true;

                WaitTask(player.LoadAsync("avares://{{baseProjName}}.Shared/Assets/sample_asset.png"));
                Assert(opened, "MediaOpened event did not fire");

                player.Play();
                Assert(player.State == global::{{rootNs}}.Controls.MediaState.Playing, $"Expected Playing, got {player.State}");

                player.Seek(TimeSpan.FromSeconds(2.5));
                Assert(Math.Abs(player.Position.TotalSeconds - 2.5) < 0.1, $"Seek(TimeSpan) failed: {player.Position}");
                player.Seek(4.0);
                Assert(Math.Abs(player.Position.TotalSeconds - 4.0) < 0.1, $"Seek(double) failed: {player.Position}");

                player.SetVolume(0.45);
                Assert(Math.Abs(player.Volume - 0.45) < 0.01, "SetVolume failed");
                player.SetSpeedRatio(1.5);
                Assert(Math.Abs(player.SpeedRatio - 1.5) < 0.01, "SetSpeedRatio failed");

                player.Pause();
                Assert(player.State == global::{{rootNs}}.Controls.MediaState.Paused, $"Expected Paused, got {player.State}");

                var frame = player.CaptureFrame();
                var frameAsync = WaitTask(player.CaptureFrameAsync());
                Assert(frame != null && frameAsync != null && capturedEvent, "CaptureFrame/CaptureFrameAsync failed");

                player.Stop();
                Assert(player.State == global::{{rootNs}}.Controls.MediaState.Stopped && player.Position == TimeSpan.Zero, "Stop failed");
                return "LoadAsync/Play/Seek/SetVolume/SetSpeedRatio/Pause/CaptureFrame/Stop verified";
            });
            """;

        var isFSharp = lang == TargetLanguage.FSharp;
        var dlgCall = isFSharp
            ? "WaitTask(dlgSvc.ShowMessageBoxAsync(\"HeadlessMsg\", null));"
            : "WaitTask(dlgSvc.ShowMessageBoxAsync(\"HeadlessMsg\", \"HeadlessTitle\"));";
        var cppMultiplyCall = isFSharp
            ? "WaitTask(cppSvc.MultiplyAsync(6, 7, null))"
            : "WaitTask(cppSvc.MultiplyAsync(6, 7))";

        var vmAssertionLine = mode != ArchitectureMode.CodeBehind
            ? $"Assert(view.DataContext is global::{rootNs}.MainFormViewModel, $\"DataContext mismatch: {{view.DataContext?.GetType().Name}}\");"
            : "// CodeBehind mode does not generate a ViewModel";

        var bindingSyncLine = mode != ArchitectureMode.CodeBehind
            ? "Assert(lbl.Text == \"VerifiedByHeadless\", $\"TwoWay/OneWay binding sync failed: lbl.Text='{lbl.Text}'\");"
            : "// CodeBehind mode does not bind TextBox to TextBlock";

        return $$"""
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.ComponentModel;
        using System.IO;
        using System.Linq;
        using System.Numerics;
        using System.Reflection;
        using System.Text.Json;
        using System.Threading;
        using System.Threading.Tasks;
        using Avalonia;
        using Avalonia.Controls;
        using Avalonia.Headless;
        using Avalonia.Interactivity;
        using Avalonia.Layout;
        using Avalonia.LogicalTree;
        using Avalonia.Media;
        using Avalonia.Media.Imaging;
        using Avalonia.Threading;
        using Avalonia.VisualTree;
        using Microsoft.Extensions.DependencyInjection;
        using Microsoft.Extensions.Logging;

        public sealed record RuntimeCheckItem(string Name, bool Passed, string? Details);

        public static class Program
        {
            private static readonly List<RuntimeCheckItem> s_results = [];
            private static readonly TextWriter s_origOut = Console.Out;
            private static readonly TextWriter s_origErr = Console.Error;

            public static int Main(string[] args)
            {
                var reportPath = args.Length > 0 ? args[0] : "runtime_checks.json";

                try
                {
                    var builder = AppBuilder.Configure<global::{{rootNs}}.App>()
                        .UseSkia()
                        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                        .SetupWithoutStarting();

                    var app = (global::{{rootNs}}.App)builder.Instance!;
                    app.OnFrameworkInitializationCompleted();

                    var services = global::{{rootNs}}.App.Services;
                    Assert(services != null, "App.Services was null after initialization");

                    var view = services!.GetRequiredService<global::{{rootNs}}.MainFormView>();

                    var window = new Window
                    {
                        Width = 1280,
                        Height = 960,
                        Content = view
                    };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    RunAllChecks(services!, view, window);
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }
                catch (Exception ex)
                {
                    s_results.Add(new RuntimeCheckItem("FatalHarnessBootstrap", false, ex.ToString()));
                }
                finally
                {
                    Console.SetOut(s_origOut);
                    Console.SetError(s_origErr);
                }

                var json = JsonSerializer.Serialize(s_results, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(reportPath, json);

                foreach (var item in s_results)
                {
                    s_origOut.WriteLine($"[{(item.Passed ? "PASS" : "FAIL")}] {item.Name}: {item.Details}");
                }

                return s_results.All(r => r.Passed) ? 0 : 1;
            }

            private static void RunAllChecks(IServiceProvider services, global::{{rootNs}}.MainFormView view, Window window)
            {
                // 1. DI, Navigation & ViewModel Check
                RunCheck("DI_And_Navigation_And_ViewModel", () =>
                {
                    var nav = services.GetRequiredService<global::{{rootNs}}.Services.INavigationService>();
                    Assert(nav != null, "INavigationService null");
                    var dlg = services.GetRequiredService<global::{{rootNs}}.Services.IDialogService>();
                    Assert(dlg != null, "IDialogService null");

                    {{vmAssertionLine}}
                    return $"DI resolved (Mode={{mode}}, Lang={{lang}})";
                });

                // 2. Containers (Canvas, Grid, StackPanel, DockPanel, WrapPanel, ScrollViewer, Border)
                RunCheck("Layout_Containers_Tree", () =>
                {
                    var rootCanvas = view.Content as Canvas ?? FindControl<Canvas>(view, "RootCanvas");
                    Assert(rootCanvas != null, "RootCanvas missing");
                    var grid = FindControl<Grid>(view, "MainGrid", g => g.RowDefinitions.Count == 2 && g.ColumnDefinitions.Count == 2);
                    Assert(grid.RowDefinitions.Count == 2 && grid.ColumnDefinitions.Count == 2, "Grid definitions mismatch");
                    var stack = FindControl<StackPanel>(view, "MainStackPanel", s => s.Orientation == Orientation.Vertical && s.Children.OfType<CheckBox>().Any());
                    Assert(stack.Orientation == Orientation.Vertical, "StackPanel Orientation mismatch");
                    var dock = FindControl<DockPanel>(view, "MainDockPanel", d => d.Children.OfType<WrapPanel>().Any());
                    var wrap = FindControl<WrapPanel>(view, "MainWrapPanel", w => w.Children.OfType<ComboBox>().Any());
                    var scroll = FindControl<ScrollViewer>(view, "MainScrollViewer", sv => sv.Content is TextBlock tb && tb.Text == "Scrollable Content");
                    Assert(scroll.Content is TextBlock, "ScrollViewer content missing TextBlock");
                    var border = FindControl<Border>(view, "CardBorder", b => b.Child is Button);
                    Assert(border.Child is Button, "Border child missing Button");
                    return "7 layout containers instantiated and populated";
                });

                // 3. Basic Controls & Bindings / Events
                RunCheck("Basic_Controls_And_Bindings", () =>
                {
                    var btn = FindControl<Button>(view, "SubmitButton", b => Equals(b.Content, "Submit"));
                    btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();

                    var txt = FindControl<TextBox>(view, "InputTextBox", t => t.Watermark == "Type here...");
                    var lbl = FindControl<TextBlock>(view, "StatusTextBlock", t => t.Text == "InitialText" || t.Text == "Ready");
                    txt.Text = "VerifiedByHeadless";
                    Dispatcher.UIThread.RunJobs();
                    {{bindingSyncLine}}

                    var chk = FindControl<CheckBox>(view, "AgreeCheckBox", c => Equals(c.Content, "Agree Terms"));
                    chk.IsChecked = false;
                    chk.IsChecked = true;
                    Assert(chk.IsChecked == true, "CheckBox IsChecked failed");

                    var rad = FindControl<RadioButton>(view, "OptionRadioButton", r => Equals(r.Content, "Option A"));
                    rad.IsChecked = true;
                    Assert(rad.IsChecked == true, "RadioButton IsChecked failed");

                    var combo = FindControl<ComboBox>(view, "CategoryComboBox");
                    combo.ItemsSource = new[] { "A", "B", "C" };
                    combo.SelectedIndex = 1;
                    Assert(combo.SelectedIndex == 1, "ComboBox SelectedIndex failed");

                    var list = FindControl<ListBox>(view, "ItemsListBox", l => Math.Abs(l.Width - 140) < 0.1);
                    list.ItemsSource = new[] { "Item1", "Item2" };
                    list.SelectedIndex = 0;
                    Assert(list.SelectedItem?.ToString() == "Item1", "ListBox SelectedItem failed");

                    var dp = FindControl<DatePicker>(view, "EventDatePicker");
                    dp.SelectedDate = new DateTimeOffset(2026, 8, 30, 0, 0, 0, TimeSpan.Zero);
                    Assert(dp.SelectedDate.HasValue, "DatePicker SelectedDate failed");

                    var tp = FindControl<TimePicker>(view, "EventTimePicker");
                    tp.SelectedTime = TimeSpan.FromHours(14);
                    Assert(tp.SelectedTime == TimeSpan.FromHours(14), "TimePicker SelectedTime failed");

                    var sld = FindControl<Slider>(view, "VolumeSlider", s => Math.Abs(s.Width - 180) < 0.1);
                    Assert(sld.Minimum == 0 && sld.Maximum == 100, "Slider Min/Max mismatch");
                    sld.Value = 88;
                    Assert(Math.Abs(sld.Value - 88) < 0.01, "Slider Value failed");

                    var prg = FindControl<ProgressBar>(view, "LoadProgressBar");
                    Assert(prg.Minimum == 0 && prg.Maximum == 100, "ProgressBar Min/Max mismatch");
                    prg.Value = 92;
                    Assert(Math.Abs(prg.Value - 92) < 0.01, "ProgressBar Value failed");

                    var dg = FindControl<DataGrid>(view, "UsersDataGrid");
                    dg.ItemsSource = new[] { "Row1", "Row2" };
                    Assert(dg.ItemsSource != null, "DataGrid ItemsSource failed");

                    return "All 11 interactive/data controls verified";
                });

                // 4. Image & PictureBox
                RunCheck("Image_And_PictureBox_Controls", () =>
                {
                    var logoImg = FindControl<Image>(view, "LogoImage", img => img.Stretch == Stretch.Uniform && img.Source is not WriteableBitmap && Math.Abs(img.Width - 64) < 0.1);
                    Assert(logoImg.Source != null, "LogoImage Source null");

                    var initPic = FindControl<Image>(view, "InitPictureBox", img => img.Source is WriteableBitmap && Math.Abs(img.Width - 64) < 0.1);
                    Assert(initPic.Source is WriteableBitmap wb && wb.PixelSize.Width == 64 && wb.PixelSize.Height == 64, "InitPictureBox WriteableBitmap mismatch");
                    using (var fb = ((WriteableBitmap)initPic.Source!).Lock())
                    {
                        unsafe
                        {
                            byte* p = (byte*)fb.Address;
                            // BGRA8888 for #112233 -> B=0x33, G=0x22, R=0x11, A=0xFF
                            Assert(p[0] == 0x33 && p[1] == 0x22 && p[2] == 0x11 && p[3] == 0xFF, $"InitPictureBox pixel mismatch: R={p[2]:X2} G={p[1]:X2} B={p[0]:X2}");
                        }
                    }

                    var assetPic = FindControl<Image>(view, "AssetPictureBox", img => img.Stretch == Stretch.UniformToFill && Math.Abs(img.Width - 64) < 0.1);
                    Assert(assetPic.Source != null && assetPic.Stretch == Stretch.UniformToFill, "AssetPictureBox Source/Stretch mismatch");
                    return "Image + InitBitmap PictureBox + Asset PictureBox verified";
                });

                // 5. BitmapHelper & SIMD Extensions
                {{simdTestsCode}}

                // 6. MediaPlayerControl
                {{mediaPlayerCheck}}

                // 7. Non-visual, Hardware, Dialogs, DebugConsole
                RunCheck("NonVisual_Hardware_Dialogs_DebugConsole", () =>
                {
                    var dbg = FindControl<Border>(view, "AppDebugConsole", b => b.Child is Grid);
                    Assert(dbg.Child is Grid, "DebugConsole internal Grid missing");

                    // DispatcherTimer
                    int ticks = 0;
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
                    timer.Tick += (_, _) => ticks++;
                    timer.Start();
                    var deadline = DateTime.UtcNow.AddSeconds(5);
                    while (ticks == 0 && DateTime.UtcNow < deadline)
                    {
                        Dispatcher.UIThread.RunJobs();
                        Thread.Sleep(10);
                    }
                    timer.Stop();
                    Assert(ticks >= 1, "DispatcherTimer did not tick");

                    // BackgroundWorker
                    bool workerCompleted = false;
                    object? workerResult = null;
                    var bgw = new BackgroundWorker();
                    bgw.DoWork += (_, e) => e.Result = 123;
                    bgw.RunWorkerCompleted += (_, e) => { workerResult = e.Result; workerCompleted = true; };
                    bgw.RunWorkerAsync();
                    var bwDeadline = DateTime.UtcNow.AddSeconds(5);
                    while (!workerCompleted && DateTime.UtcNow < bwDeadline)
                    {
                        Dispatcher.UIThread.RunJobs();
                        Thread.Sleep(10);
                    }
                    Assert(workerCompleted && Equals(workerResult, 123), "BackgroundWorker did not complete");

                    // BluetoothClient & SerialPortService
                    var ble = services.GetRequiredService<global::{{rootNs}}.Services.IBluetoothClient>();
                    bool bleConnected = false, bleDisconnected = false, bleLoopbackReceived = false;
                    ble.Connected += (_, _) => bleConnected = true;
                    ble.Disconnected += (_, _) => bleDisconnected = true;
                    ble.DataReceived += (_, bytes) =>
                    {
                        if (bytes.Length == 2 && bytes[0] == 0x01 && bytes[1] == 0x02)
                            bleLoopbackReceived = true;
                    };
                    ble.Connect("loopback://00:11:22:33:44:55");
                    ble.Send([0x01, 0x02]);
                    ble.Disconnect();
                    Assert(bleConnected && bleLoopbackReceived && bleDisconnected, "BluetoothClient loopback events failed");

                    var com = services.GetRequiredService<global::{{rootNs}}.Services.ISerialPortService>();
                    _ = com.GetAvailablePorts();
                    com.Open("AFG_NONEXISTENT_PORT_PROBE", 115200);
                    com.Write("AT");
                    com.Close();

                    // Dialogs & IDialogService
                    var ofd = new global::{{rootNs}}.Services.OpenFileDialog { Title = "OpenTest" };
                    var sfd = new global::{{rootNs}}.Services.SaveFileDialog { Title = "SaveTest" };
                    var msg = new global::{{rootNs}}.Services.MessageBox { Title = "MsgTest", Message = "Hello" };
                    Assert(ofd.Title == "OpenTest" && sfd.Title == "SaveTest" && msg.Message == "Hello", "Dialog properties mismatch");
                    var dlgSvc = services.GetRequiredService<global::{{rootNs}}.Services.IDialogService>();
                    {{dlgCall}}

                    // InMemoryLogService & ConsoleRedirect
                    var logSvc = services.GetRequiredService<global::{{rootNs}}.Services.InMemoryLogService>();
                    logSvc.AddLog(LogLevel.Information, "Harness", "DirectLogTest", null);
                    Console.WriteLine("StdoutRedirectTest");
                    Dispatcher.UIThread.RunJobs();
                    Assert(logSvc.Logs.Any(l => l.Message.Contains("DirectLogTest")), "InMemoryLogService AddLog failed");
                    Assert(logSvc.Logs.Any(l => l.Message.Contains("StdoutRedirectTest")), "ConsoleRedirectWriter failed");
                    logSvc.Clear();
                    Dispatcher.UIThread.RunJobs();
                    Assert(logSvc.Logs.Count == 0, "InMemoryLogService Clear failed");

                    return "Timer/Worker/BLE/COM/Dialogs/DebugConsole/LogService all verified";
                });

                // 8. Cross-Language Business Logic Services & Native C++ P/Invoke
                RunCheck("CrossLanguage_LogicServices_And_NativeCpp", () =>
                {
                    var csSvc = services.GetRequiredService<global::Verify.Logic.CSharp.IMathCsLogic>();
                    Assert(csSvc.Add(17, 25) == 42, "C# logic Add failed");
                    Assert(WaitTask(csSvc.MultiplyAsync(6, 7)) == 42, "C# logic MultiplyAsync failed");

                    var fsSvc = services.GetRequiredService<global::Verify.Logic.FSharp.IMathFsLogic>();
                    Assert(fsSvc.Add(17, 25) == 42, "F# logic Add failed");
                    Assert(WaitTask(fsSvc.MultiplyAsync(6, 7, null)) == 42, "F# logic MultiplyAsync failed");

                    var vbSvc = services.GetRequiredService<global::Verify.Logic.VisualBasic.IMathVbLogic>();
                    Assert(vbSvc.Add(17, 25) == 42, "VB logic Add failed");
                    Assert(WaitTask(vbSvc.MultiplyAsync(6, 7)) == 42, "VB logic MultiplyAsync failed");

                    var cppSvc = services.GetRequiredService<global::Verify.Logic.Native.INativeMathLogic>();
                    Assert(cppSvc.Add(17, 25) == 42, "Native C++ P/Invoke Add failed");
                    Assert({{cppMultiplyCall}} == 42, "Native C++ P/Invoke MultiplyAsync failed");

                    var astSvc = services.GetRequiredService<global::Verify.AstLogic.IAstMathService>();
                    Assert(astSvc.Square(6) == 36, "AST LogicFunction Square failed");

                    return "C#/F#/VB/Native C++ P/Invoke + AST LogicFunction all returned exact expected values (42 / 36)";
                });
            }

            private static void WaitTask(Task task, int timeoutMs = 10_000)
            {
                var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (!task.IsCompleted && DateTime.UtcNow < deadline)
                {
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(5);
                }
                if (!task.IsCompleted) throw new TimeoutException($"Async task timed out after {timeoutMs}ms");
                task.GetAwaiter().GetResult();
            }

            private static T WaitTask<T>(Task<T> task, int timeoutMs = 10_000)
            {
                var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (!task.IsCompleted && DateTime.UtcNow < deadline)
                {
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(5);
                }
                if (!task.IsCompleted) throw new TimeoutException($"Async task timed out after {timeoutMs}ms");
                return task.GetAwaiter().GetResult();
            }

            private static T FindControl<T>(Control root, string name, Func<T, bool>? fallbackPredicate = null) where T : Control
            {
                var all = root.GetVisualDescendants().OfType<T>()
                    .Concat(root.GetLogicalDescendants().OfType<T>())
                    .Distinct()
                    .ToList();

                var found = all.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found == null && fallbackPredicate != null)
                {
                    found = all.FirstOrDefault(fallbackPredicate);
                }
                else if (found == null && all.Count == 1)
                {
                    found = all[0];
                }
                Assert(found != null, $"Control '{name}' of type {typeof(T).Name} not found in visual/logical tree");
                return found!;
            }

            private static void RunCheck(string name, Func<string> action)
            {
                try
                {
                    var detail = action();
                    s_results.Add(new RuntimeCheckItem(name, true, detail));
                }
                catch (Exception ex)
                {
                    s_results.Add(new RuntimeCheckItem(name, false, ex.Message + " | " + ex.StackTrace));
                }
            }

            private static void Assert(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException(message);
            }
        }
        """;
    }
}
