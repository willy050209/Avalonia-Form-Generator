// filepath: src/AFG.Generators/ProjectExport/ProjectExportService.cs
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Logic;
using AFG.Generators.Constants;
using AFG.Generators.CSharpMarkup;
using AFG.Generators.FSharp;
using AFG.Generators.Logic;
using AFG.Generators.Mvvm;
using AFG.Generators.VisualBasic;

namespace AFG.Generators.ProjectExport;

/// <summary>
/// 專案匯出選項設定。
/// </summary>
public sealed record ProjectExportOptions(
    bool IncludeMobileProject = true,
    bool IncludeLicense = false,
    string? CustomProjectName = null);

/// <summary>
/// 產出具備相依性注入 (DI)、多表單導航 (NavigationService) 與跨平台多專案架構 (.Shared, .Desktop, 可選 .Android) 之 Avalonia 現代化方案匯出服務。
/// </summary>
public sealed class ProjectExportService(FormCodeGenerator? codeGenerator = null)
{
    private readonly FormCodeGenerator _codeGenerator = codeGenerator ?? new FormCodeGenerator();
    private readonly FSharpViewGenerator _fsharpViewGenerator = new();
    private readonly FSharpViewModelGenerator _fsharpViewModelGenerator = new();
    private readonly VisualBasicViewGenerator _vbViewGenerator = new();
    private readonly VisualBasicViewModelGenerator _vbViewModelGenerator = new();

    /// <summary>
    /// 生成包含 Visual Studio 現代化方案檔 (.slnx)、.Shared 共用核心、.Desktop 桌面宿主及可選 .Android 行動端專案的單一表單檔案集合。
    /// </summary>
    public IReadOnlyList<GeneratedSourceFile> GenerateFullProject(FormDocument document, ProjectExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return GenerateMultiFormProject(FormProjectDefinition.FromSingleDocument(document), options);
    }

    /// <summary>
    /// 生成包含多表單 (Multi-Form) 與導航服務 (NavigationService) 的完整跨平台方案檔案集合。
    /// </summary>
    public IReadOnlyList<GeneratedSourceFile> GenerateMultiFormProject(FormProjectDefinition project, ProjectExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        options ??= new ProjectExportOptions();

        if (project.Documents.Count == 0)
        {
            throw new ArgumentException("專案必須至少包含一個表單文檔。", nameof(project));
        }

        if (project.TargetLanguage == TargetLanguage.FSharp)
        {
            return GenerateFSharpProject(project, options);
        }

        if (project.TargetLanguage == TargetLanguage.VisualBasic)
        {
            return GenerateVisualBasicProject(project, options);
        }

        var files = new List<GeneratedSourceFile>();
        var rawProjectName = string.IsNullOrWhiteSpace(options.CustomProjectName) ? project.ProjectName : options.CustomProjectName;
        var baseProjectName = SanitizeProjectName(rawProjectName);

        var sharedProjectName = $"{baseProjectName}.Shared";
        var desktopProjectName = $"{baseProjectName}.Desktop";
        var androidProjectName = $"{baseProjectName}.Android";

        var sharedDir = Path.Combine("src", sharedProjectName);
        var desktopDir = Path.Combine("src", desktopProjectName);
        var androidDir = Path.Combine("src", androidProjectName);

        // ==========================================
        // 1. 方案根目錄：Visual Studio 現代化方案檔 (.slnx)
        // ==========================================
        var slnxBuilder = new StringBuilder();
        slnxBuilder.AppendLine("<Solution>");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{sharedProjectName}/{sharedProjectName}.csproj\" />");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{desktopProjectName}/{desktopProjectName}.csproj\" />");
        if (options.IncludeMobileProject)
        {
            slnxBuilder.AppendLine($"  <Project Path=\"src/{androidProjectName}/{androidProjectName}.csproj\" />");
        }

        var sharedProjectReferences = new StringBuilder();
        var logicDiRegistrations = new StringBuilder();
        ProcessLogicServicesCSharp(project, baseProjectName, sharedProjectName, sharedDir, slnxBuilder, sharedProjectReferences, logicDiRegistrations, files);

        slnxBuilder.AppendLine("</Solution>");
        files.Add(new GeneratedSourceFile($"{baseProjectName}.slnx", slnxBuilder.ToString().TrimEnd(), SourceFileType.SolutionFile));

        // 方案根目錄：LICENSE (可選), .gitignore 與 .editorconfig
        if (options.IncludeLicense)
        {
            var mitLicenseContent = $"""
            MIT License

            Copyright (c) {DateTime.Now.Year}

            Permission is hereby granted, free of charge, to any person obtaining a copy
            of this software and associated documentation files (the "Software"), to deal
            in the Software without restriction, including without limitation the rights
            to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
            copies of the Software, and to permit persons to whom the Software is
            furnished to do so, subject to the following conditions:

            The above copyright notice and this permission notice shall be included in all
            copies or substantial portions of the Software.

            THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
            IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
            FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
            AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
            LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
            OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
            SOFTWARE.
            """;
            files.Add(new GeneratedSourceFile("LICENSE", mitLicenseContent, SourceFileType.ProjectFile));
        }

        var gitignoreContent = """
        ## Visual Studio & .NET
        .vs/
        [Bb]in/
        [Oo]bj/
        *.user
        *.suo
        *.userosscache
        *.sln.docstates
        .idea/
        *.apk
        *.aab
        """;
        files.Add(new GeneratedSourceFile(".gitignore", gitignoreContent, SourceFileType.ProjectFile));

        var editorconfigContent = """
        root = true

        [*]
        indent_style = space
        indent_size = 4
        end_of_line = lf
        charset = utf-8
        trim_trailing_whitespace = true
        insert_final_newline = true

        [*.cs]
        csharp_prefer_braces = true:suggestion
        csharp_prefer_simple_using_statement = true:suggestion
        csharp_style_namespace_declarations = file_scoped:suggestion
        """;
        files.Add(new GeneratedSourceFile(".editorconfig", editorconfigContent, SourceFileType.ProjectFile));

        // ==========================================
        // 2. 共用核心專案：src/{ProjectName}.Shared/
        // ==========================================
        var hasDataGrid = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.DataGrid);

        var dataGridPkgRef = hasDataGrid
            ? $"\n            <PackageReference Include=\"Avalonia.Controls.DataGrid\" Version=\"{PackageVersions.Avalonia}\" />"
            : string.Empty;

        var hasSerialPortPkg = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.SerialPortService) ||
            project.Documents.SelectMany(d => d.InjectedServices).Any(s => s.InterfaceName == "ISerialPortService");
        var serialPortPkgRef = hasSerialPortPkg
            ? $"\n            <PackageReference Include=\"System.IO.Ports\" Version=\"{PackageVersions.SystemIoPorts}\" />"
            : string.Empty;

        var sharedCsprojProjectRefsXml = sharedProjectReferences.Length > 0
            ? $"\n          <ItemGroup>\n{sharedProjectReferences.ToString().TrimEnd()}\n          </ItemGroup>"
            : string.Empty;

        var sharedCsprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
            <LangVersion>latest</LangVersion>
            <RootNamespace>{project.RootNamespace}</RootNamespace>
            <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
            <NoWarn>$(NoWarn);NU1903;CS8618</NoWarn>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Avalonia" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Themes.Fluent" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />{dataGridPkgRef}{serialPortPkgRef}
            <PackageReference Include="CommunityToolkit.Mvvm" Version="{PackageVersions.CommunityToolkitMvvm}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
            <PackageReference Include="Microsoft.Extensions.Logging" Version="{PackageVersions.MicrosoftExtensionsLogging}" />
          </ItemGroup>

          <ItemGroup>
            <AvaloniaResource Include="Assets/**" />
            <None Update="Assets/**" CopyToOutputDirectory="PreserveNewest" />
          </ItemGroup>{sharedCsprojProjectRefsXml}
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, $"{sharedProjectName}.csproj"), sharedCsprojContent, SourceFileType.ProjectFile));

        // 彙整所有文檔注入的服務 (包含 AST 中硬體通訊不可視元件)
        var hardwareServiceNodes = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Where(n => n.Type is ControlType.BluetoothClient or ControlType.SerialPortService)
            .ToList();

        var synthesizedServices = new List<ServiceDependencyDefinition>();
        if (hardwareServiceNodes.Any(n => n.Type == ControlType.BluetoothClient))
        {
            synthesizedServices.Add(new ServiceDependencyDefinition { InterfaceName = "IBluetoothClient", ImplementationName = "BluetoothClient" });
        }
        if (hardwareServiceNodes.Any(n => n.Type == ControlType.SerialPortService))
        {
            synthesizedServices.Add(new ServiceDependencyDefinition { InterfaceName = "ISerialPortService", ImplementationName = "SerialPortService" });
        }

        var allServices = project.Documents
            .SelectMany(d => d.InjectedServices)
            .Concat(synthesizedServices)
            .DistinctBy(s => s.InterfaceName)
            .ToList();

        var logicServiceInterfaces = project.LogicServices
            .Concat(project.Documents.SelectMany(LogicServiceAggregator.AggregateFromDocument))
            .Select(s => s.InterfaceName)
            .ToHashSet();
        var nonLogicServices = allServices.Where(s => !logicServiceInterfaces.Contains(s.InterfaceName)).ToList();
        var serviceRegistrations = nonLogicServices.Count > 0
            ? string.Join("\n", nonLogicServices.Select(s => $"        services.AddSingleton<{s.InterfaceName}, {(!string.IsNullOrEmpty(s.ImplementationName) ? s.ImplementationName : (s.InterfaceName.StartsWith('I') ? s.InterfaceName[1..] : $"{s.InterfaceName}Impl"))}>();")) + "\n"
            : string.Empty;

        if (logicDiRegistrations.Length > 0)
        {
            serviceRegistrations += logicDiRegistrations.ToString();
        }

        // 彙整所有 View 與 ViewModel 註冊
        var viewRegistrations = new StringBuilder();
        foreach (var doc in project.Documents)
        {
            if (doc.ArchitectureMode == ArchitectureMode.CodeBehind)
            {
                viewRegistrations.AppendLine($"        // 註冊 {doc.ViewClassName} (Code-Behind 模式)");
                viewRegistrations.AppendLine($"        services.AddTransient<{doc.ViewClassName}>();");
            }
            else
            {
                viewRegistrations.AppendLine($"        // 註冊 {doc.ViewClassName} 與對應 ViewModel");
                viewRegistrations.AppendLine($"        services.AddTransient<{doc.ViewModelClassName}>();");
                viewRegistrations.AppendLine($"        services.AddTransient<{doc.ViewClassName}>(sp =>");
                viewRegistrations.AppendLine("        {");
                viewRegistrations.AppendLine($"            var view = new {doc.ViewClassName}();");
                viewRegistrations.AppendLine($"            view.DataContext = sp.GetRequiredService<{doc.ViewModelClassName}>();");
                viewRegistrations.AppendLine("            return view;");
                viewRegistrations.AppendLine("        });");
            }
        }

        var initialDoc = project.Documents.FirstOrDefault(d => d.ViewClassName == project.InitialFormName) ?? project.Documents[0];

        var minWidthProp = initialDoc.MinWidth.HasValue ? $"MinWidth = {initialDoc.MinWidth.Value.ToString(CultureInfo.InvariantCulture)},\n                        " : "";
        var minHeightProp = initialDoc.MinHeight.HasValue ? $"MinHeight = {initialDoc.MinHeight.Value.ToString(CultureInfo.InvariantCulture)},\n                        " : "";
        var maxWidthProp = initialDoc.MaxWidth.HasValue ? $"MaxWidth = {initialDoc.MaxWidth.Value.ToString(CultureInfo.InvariantCulture)},\n                        " : "";
        var maxHeightProp = initialDoc.MaxHeight.HasValue ? $"MaxHeight = {initialDoc.MaxHeight.Value.ToString(CultureInfo.InvariantCulture)},\n                        " : "";
        var bgProp = !string.IsNullOrWhiteSpace(initialDoc.BackgroundColor) ? $"Background = Brush.Parse(\"{initialDoc.BackgroundColor}\"),\n                        " : "";
        var iconProp = !string.IsNullOrWhiteSpace(initialDoc.Icon) ? $"Icon = new WindowIcon(BitmapHelper.LoadBitmap(\"{initialDoc.Icon}\")!),\n                        " : "";

        var dataGridStyleCs = hasDataGrid
            ? "\n                Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri(\"avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml\")) { Source = new Uri(\"avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml\") });"
            : string.Empty;

        // App.cs（內建 DI 相依性注入、導航容器與視窗最大化配置）
        var appCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}};

        /// <summary>
        /// 跨平台 Avalonia 應用程式主入口與全域相依性注入容器設定。
        /// </summary>
        public partial class App : Application
        {
            public static IServiceProvider Services { get; private set; } = null!;
            public static Action<IServiceCollection>? ConfigurePlatformServices { get; set; }
            private static Window? s_mainWindow;
            private static ISingleViewApplicationLifetime? s_singleViewLifetime;

            public override void Initialize()
            {
                Styles.Add(new FluentTheme());{{dataGridStyleCs}}
                RequestedThemeVariant = ThemeVariant.Dark;
            }

            public override void OnFrameworkInitializationCompleted()
            {
                // 配置相依性注入容器
                var services = new ServiceCollection();
                ConfigureServices(services);
                Services = services.BuildServiceProvider();

                // 桌面端生命週期 
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    var initialView = Services.GetRequiredService<{{initialDoc.ViewClassName}}>();
                    s_mainWindow = new Window
                    {
                        Title = Config.AppTitle,
                        Width = Config.DefaultWindowWidth,
                        Height = Config.DefaultWindowHeight,
                        {{minWidthProp}}{{minHeightProp}}{{maxWidthProp}}{{maxHeightProp}}{{bgProp}}WindowStartupLocation = WindowStartupLocation.{{initialDoc.WindowStartupLocation}},
                        WindowState = WindowState.{{initialDoc.WindowState}},
                        CanResize = Config.CanResize,
                        Topmost = Config.Topmost,
                        ShowInTaskbar = Config.ShowInTaskbar,
                        SystemDecorations = SystemDecorations.{{initialDoc.SystemDecorations}},
                        {{iconProp}}Content = initialView
                    };
                    desktop.MainWindow = s_mainWindow;
                }
                // 行動端生命週期 (Android / iOS 單視圖呈現)
                else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
                {
                    s_singleViewLifetime = singleView;
                    singleView.MainView = WrapForMobileViewport(Services.GetRequiredService<{{initialDoc.ViewClassName}}>());
                }

                base.OnFrameworkInitializationCompleted();
            }

            public static void SetActiveView(Control view)
            {
                if (s_mainWindow is not null)
                {
                    s_mainWindow.Content = view;
                }
                else if (s_singleViewLifetime is not null)
                {
                    s_singleViewLifetime.MainView = WrapForMobileViewport(view);
                }
            }

            public static Control? GetActiveView()
            {
                if (s_mainWindow?.Content is Control mainContent)
                {
                    return mainContent;
                }
                if (s_singleViewLifetime?.MainView is ScrollViewer sv && sv.Content is Control inner)
                {
                    return inner;
                }
                return s_singleViewLifetime?.MainView;
            }

            private static Control WrapForMobileViewport(Control view)
            {
                if (view is ScrollViewer) return view;

                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    VerticalContentAlignment = VerticalAlignment.Top,
                    Content = view
                };

                EventHandler<Avalonia.Controls.Platform.SafeAreaChangedArgs>? safeAreaHandler = null;
                Avalonia.Controls.Platform.IInsetsManager? attachedInsets = null;

                scrollViewer.AttachedToVisualTree += (_, _) =>
                {
                    var insets = TopLevel.GetTopLevel(scrollViewer)?.InsetsManager;
                    if (insets is null) return;
                    attachedInsets = insets;
                    scrollViewer.Padding = insets.SafeAreaPadding;
                    safeAreaHandler ??= (_, args) => scrollViewer.Padding = args.SafeAreaPadding;
                    insets.SafeAreaChanged -= safeAreaHandler;
                    insets.SafeAreaChanged += safeAreaHandler;
                };

                scrollViewer.DetachedFromVisualTree += (_, _) =>
                {
                    if (attachedInsets is not null && safeAreaHandler is not null)
                    {
                        attachedInsets.SafeAreaChanged -= safeAreaHandler;
                    }
                };

                return scrollViewer;
            }

            public static TopLevel? GetTopLevel() => s_mainWindow ?? TopLevel.GetTopLevel(s_singleViewLifetime?.MainView);
            public static Window? GetMainWindow() => s_mainWindow;

            private static void ConfigureServices(IServiceCollection services)
            {
                var logService = new InMemoryLogService();
                logService.RedirectStandardOutput();
                services.AddSingleton(logService);

                services.AddLogging(builder =>
                {
                    builder.SetMinimumLevel(LogLevel.Debug);
                    builder.AddProvider(new InMemoryLoggerProvider(logService));
                });

        {{serviceRegistrations}}
                // 註冊導航服務 (NavigationService) 與對話方塊服務 (DialogService)
                var viewRegistry = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
                {
        {{string.Join(",\n", project.Documents.Select(d => $"            [\"{d.ViewClassName}\"] = typeof({d.ViewClassName})"))}}
                };
                services.AddSingleton<INavigationService>(sp => new NavigationService(sp, viewRegistry, sp.GetService<IWindowNavigationService>()));
                services.AddSingleton<IDialogService, DialogService>();
                ConfigurePlatformServices?.Invoke(services);

        {{viewRegistrations.ToString().TrimEnd()}}
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "App.cs"), appCs, SourceFileType.ProjectFile));

        // Config.cs
        var configCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}};

        /// <summary>
        /// 全域靜態組態配置（視窗大小、標題、版本與目標平台等）。
        /// </summary>
        public static class Config
        {
            public const string AppTitle = "{{project.Title}}";
            public const string Version = "1.0.0";
            public const double DefaultWindowWidth = {{initialDoc.CanvasWidth.ToString(CultureInfo.InvariantCulture)}};
            public const double DefaultWindowHeight = {{initialDoc.CanvasHeight.ToString(CultureInfo.InvariantCulture)}};
            public const bool CanResize = {{(initialDoc.CanResize ? "true" : "false")}};
            public const bool Topmost = {{(initialDoc.Topmost ? "true" : "false")}};
            public const bool ShowInTaskbar = {{(initialDoc.ShowInTaskbar ? "true" : "false")}};
            public const bool IsMobileSupported = {{(options.IncludeMobileProject ? "true" : "false")}};
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Config.cs"), configCs, SourceFileType.ProjectFile));

        // GlobalUsings.cs
        var allLogicServices = project.LogicServices
            .Concat(project.Documents.SelectMany(LogicServiceAggregator.AggregateFromDocument))
            .ToList();
        var extraLogicUsings = allLogicServices
            .Select(s => s.Namespace)
            .Where(ns => !string.IsNullOrWhiteSpace(ns) && ns != project.RootNamespace && ns != $"{project.RootNamespace}.Services")
            .Distinct()
            .ToList();
        var globalUsingsCs = $$"""
        // <auto-generated />
        global using System;
        global using System.Collections.Generic;
        global using System.Collections.ObjectModel;
        global using System.ComponentModel;
        global using System.Diagnostics;
        global using System.Globalization;
        global using System.IO;
        global using System.Linq;
        global using System.Linq.Expressions;
        global using System.Net.Http;
        global using System.Numerics;
        global using System.Reflection;
        global using System.Runtime.CompilerServices;
        global using System.Runtime.InteropServices;
        global using System.Runtime.Intrinsics;
        global using System.Text;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using System.Windows.Input;
        global using Avalonia;
        global using Avalonia.Animation;
        global using Avalonia.Controls;
        global using Avalonia.Controls.ApplicationLifetimes;
        global using Avalonia.Controls.Primitives;
        global using Avalonia.Controls.Shapes;
        global using Avalonia.Data;
        global using Avalonia.Input;
        global using Avalonia.Interactivity;
        global using Avalonia.Layout;
        global using Avalonia.Media;
        global using Avalonia.Media.Imaging;
        global using Avalonia.Platform;
        global using Avalonia.Platform.Storage;
        global using Avalonia.Styling;
        global using Avalonia.Themes.Fluent;
        global using Avalonia.Threading;
        global using CommunityToolkit.Mvvm.ComponentModel;
        global using CommunityToolkit.Mvvm.Input;
        global using Microsoft.Extensions.DependencyInjection;
        global using Microsoft.Extensions.Logging;
        global using {{project.RootNamespace}};
        global using {{project.RootNamespace}}.Services;
        global using OpenFileDialog = {{project.RootNamespace}}.Services.OpenFileDialog;
        global using SaveFileDialog = {{project.RootNamespace}}.Services.SaveFileDialog;
        global using MessageBox = {{project.RootNamespace}}.Services.MessageBox;
        global using LogEntry = {{project.RootNamespace}}.Services.LogEntry;
        global using InMemoryLogService = {{project.RootNamespace}}.Services.InMemoryLogService;
        """;
        if (extraLogicUsings.Count > 0)
        {
            var extraUsingsStr = string.Join("\n", extraLogicUsings.Select(ns => $"global using {ns};"));
            globalUsingsCs = globalUsingsCs.Replace($"global using {project.RootNamespace}.Services;", $"global using {project.RootNamespace}.Services;\n{extraUsingsStr}");
        }
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "GlobalUsings.cs"), globalUsingsCs, SourceFileType.ProjectFile));

        // C# Declarative UI 擴充方法：Markup/AvaloniaMarkupExtensions.cs
        files.Add(new GeneratedSourceFile(
            Path.Combine(sharedDir, "Markup", "AvaloniaMarkupExtensions.cs"),
            AvaloniaMarkupExtensionsSource.Code,
            SourceFileType.ProjectFile));

        // 獨立 SIMD 影像卷積引擎與自訂算子：Helpers/ImageConvolution.cs
        files.Add(new GeneratedSourceFile(
            Path.Combine(sharedDir, "Helpers", "ImageConvolution.cs"),
            ImageConvolutionSource.Code,
            SourceFileType.ProjectFile));

        // 導航介面與實作：Services/INavigationService.cs & Services/NavigationService.cs
        var inavCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 可接收表單導覽參數通知的 ViewModel 介面。
        /// </summary>
        public interface INavigationAware
        {
            void OnNavigatedTo(object? parameter);
        }

        /// <summary>
        /// 桌面端獨立視窗與對話框導覽服務介面（行動端未註冊時會自動降級為 NavigateTo）。
        /// </summary>
        public interface IWindowNavigationService
        {
            void ShowWindow(Control view, string title, object? parameter = null);
            Task ShowDialogAsync(Control view, string title, object? parameter = null);
        }

        /// <summary>
        /// 提供多表單與頁面間切換、返回堆疊、傳參與獨立視窗導航的統一介面。
        /// </summary>
        public interface INavigationService
        {
            bool CanGoBack { get; }
            void NavigateTo<TView>(object? parameter = null) where TView : Control;
            void NavigateTo(Type viewType, object? parameter = null);
            void NavigateTo(string formName, object? parameter = null);
            void GoBack();
            void ShowWindow<TView>(object? parameter = null) where TView : Control;
            void ShowWindow(string formName, object? parameter = null);
            Task ShowDialogAsync<TView>(object? parameter = null) where TView : Control;
            Task ShowDialogAsync(string formName, object? parameter = null);
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "INavigationService.cs"), inavCs, SourceFileType.ProjectFile));

        var navCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 透過 DI 容器、歷史堆疊與 App 宿主進行視圖切換的導航服務實作。
        /// </summary>
        public sealed class NavigationService(
            IServiceProvider serviceProvider,
            IReadOnlyDictionary<string, Type>? viewRegistry = null,
            IWindowNavigationService? windowNavigationService = null) : INavigationService
        {
            private readonly Stack<Control> _history = new();

            public bool CanGoBack => _history.Count > 0;

            public void NavigateTo<TView>(object? parameter = null) where TView : Control =>
                NavigateTo(typeof(TView), parameter);

            public void NavigateTo(Type viewType, object? parameter = null)
            {
                ArgumentNullException.ThrowIfNull(viewType);
                var current = App.GetActiveView();
                if (current is not null)
                {
                    _history.Push(current);
                }
                var view = (Control)serviceProvider.GetRequiredService(viewType);
                NotifyNavigated(view, parameter);
                App.SetActiveView(view);
            }

            public void NavigateTo(string formName, object? parameter = null)
            {
                if (viewRegistry is not null && viewRegistry.TryGetValue(formName, out var viewType))
                {
                    NavigateTo(viewType, parameter);
                }
            }

            public void GoBack()
            {
                if (_history.Count > 0)
                {
                    var previous = _history.Pop();
                    App.SetActiveView(previous);
                }
            }

            public void ShowWindow<TView>(object? parameter = null) where TView : Control =>
                ShowWindowCore(typeof(TView), typeof(TView).Name, parameter);

            public void ShowWindow(string formName, object? parameter = null)
            {
                if (viewRegistry is not null && viewRegistry.TryGetValue(formName, out var viewType))
                {
                    ShowWindowCore(viewType, formName, parameter);
                }
            }

            public Task ShowDialogAsync<TView>(object? parameter = null) where TView : Control =>
                ShowDialogCoreAsync(typeof(TView), typeof(TView).Name, parameter);

            public Task ShowDialogAsync(string formName, object? parameter = null)
            {
                if (viewRegistry is not null && viewRegistry.TryGetValue(formName, out var viewType))
                {
                    return ShowDialogCoreAsync(viewType, formName, parameter);
                }
                return Task.CompletedTask;
            }

            private void ShowWindowCore(Type viewType, string title, object? parameter)
            {
                if (windowNavigationService is null)
                {
                    NavigateTo(viewType, parameter);
                    return;
                }
                var view = (Control)serviceProvider.GetRequiredService(viewType);
                NotifyNavigated(view, parameter);
                windowNavigationService.ShowWindow(view, title, parameter);
            }

            private Task ShowDialogCoreAsync(Type viewType, string title, object? parameter)
            {
                if (windowNavigationService is null)
                {
                    NavigateTo(viewType, parameter);
                    return Task.CompletedTask;
                }
                var view = (Control)serviceProvider.GetRequiredService(viewType);
                NotifyNavigated(view, parameter);
                return windowNavigationService.ShowDialogAsync(view, title, parameter);
            }

            private static void NotifyNavigated(Control view, object? parameter)
            {
                if (view.DataContext is INavigationAware aware)
                {
                    aware.OnNavigatedTo(parameter);
                }
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "NavigationService.cs"), navCs, SourceFileType.ProjectFile));

        // 對話方塊介面與實作：Services/IDialogService.cs & Services/DialogService.cs & Services/MessageBoxWindow.cs
        var idialogCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 提供檔案選取、儲存與訊息對話框的統一跨平台服務介面。
        /// </summary>
        public interface IDialogService
        {
            string? ShowOpenFileDialog(string title = "開啟檔案", string? filter = null);
            Task<string?> ShowOpenFileDialogAsync(string title = "開啟檔案", string? filter = null);
            string? ShowSaveFileDialog(string title = "儲存檔案", string defaultFileName = "Untitled", string? defaultExtension = null, string? filter = null);
            Task<string?> ShowSaveFileDialogAsync(string title = "儲存檔案", string defaultFileName = "Untitled", string? defaultExtension = null, string? filter = null);
            bool ShowMessageBox(string message, string title = "提示");
            Task<bool> ShowMessageBoxAsync(string message, string title = "提示");
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "IDialogService.cs"), idialogCs, SourceFileType.ProjectFile));

        var dialogCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 透過 Avalonia 現代化 StorageProvider 與自訂 MessageBox 對話框實現的對話方塊服務。
        /// </summary>
        public sealed class DialogService : IDialogService
        {
            public string? ShowOpenFileDialog(string title = "開啟檔案", string? filter = null) =>
                RunSynchronously(() => ShowOpenFileDialogAsync(title, filter));

            public async Task<string?> ShowOpenFileDialogAsync(string title = "開啟檔案", string? filter = null)
            {
                var topLevel = App.GetTopLevel();
                if (topLevel?.StorageProvider is null) return null;

                var options = new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false
                };

                if (!string.IsNullOrWhiteSpace(filter))
                {
                    options.FileTypeFilter =
                    [
                        new FilePickerFileType(filter)
                        {
                            Patterns = [$"{filter}", "*.json", "*.*"]
                        }
                    ];
                }

                var files = await topLevel.StorageProvider.OpenFilePickerAsync(options);
                return files.Count > 0 ? files[0].Path.LocalPath : null;
            }

            public string? ShowSaveFileDialog(string title = "儲存檔案", string defaultFileName = "Untitled", string? defaultExtension = null, string? filter = null) =>
                RunSynchronously(() => ShowSaveFileDialogAsync(title, defaultFileName, defaultExtension, filter));

            public async Task<string?> ShowSaveFileDialogAsync(string title = "儲存檔案", string defaultFileName = "Untitled", string? defaultExtension = null, string? filter = null)
            {
                var topLevel = App.GetTopLevel();
                if (topLevel?.StorageProvider is null) return null;

                var options = new FilePickerSaveOptions
                {
                    Title = title,
                    SuggestedFileName = defaultFileName,
                    DefaultExtension = defaultExtension
                };

                if (!string.IsNullOrWhiteSpace(filter))
                {
                    options.FileTypeChoices =
                    [
                        new FilePickerFileType(filter)
                        {
                            Patterns = [$"*.{filter}", "*.*"]
                        }
                    ];
                }

                var file = await topLevel.StorageProvider.SaveFilePickerAsync(options);
                return file?.Path.LocalPath;
            }

            public bool ShowMessageBox(string message, string title = "提示") =>
                RunSynchronously(() => ShowMessageBoxAsync(message, title));

            public async Task<bool> ShowMessageBoxAsync(string message, string title = "提示")
            {
                var window = App.GetMainWindow();
                if (window is null) return false;

                var dialog = new MessageBoxWindow(title, message);
                return await dialog.ShowDialog<bool>(window);
            }

            private static T RunSynchronously<T>(Func<Task<T>> taskFunc)
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    var frame = new DispatcherFrame();
                    T result = default!;
                    Exception? error = null;

                    _ = taskFunc().ContinueWith(t =>
                    {
                        if (t.IsFaulted) error = t.Exception?.GetBaseException() ?? t.Exception;
                        else result = t.Result;
                        frame.Continue = false;
                    }, TaskScheduler.FromCurrentSynchronizationContext());

                    Dispatcher.UIThread.PushFrame(frame);
                    if (error is not null) throw error;
                    return result;
                }
                else
                {
                    return Dispatcher.UIThread.InvokeAsync(taskFunc).GetAwaiter().GetResult();
                }
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "DialogService.cs"), dialogCs, SourceFileType.ProjectFile));

        var msgWindowCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 跨平台現代化訊息對話視窗。
        /// </summary>
        public sealed class MessageBoxWindow : Window
        {
            public MessageBoxWindow(string title, string message)
            {
                Title = title;
                Width = 380;
                Height = 160;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                CanResize = false;
                Background = Brush.Parse("#18181B");

                var grid = new Grid
                {
                    Margin = new Thickness(20),
                    RowDefinitions = new RowDefinitions("*, Auto")
                };

                var textBlock = new TextBlock
                {
                    Text = message,
                    Foreground = Brushes.White,
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(textBlock, 0);

                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 10
                };
                Grid.SetRow(buttonPanel, 1);

                var okButton = new Button
                {
                    Content = "確定",
                    Padding = new Thickness(16, 6),
                    Background = Brush.Parse("#27272A"),
                    Foreground = Brushes.White
                };
                okButton.Click += (s, e) => Close(true);

                var cancelButton = new Button
                {
                    Content = "取消",
                    Padding = new Thickness(16, 6),
                    Background = Brush.Parse("#27272A"),
                    Foreground = Brushes.White
                };
                cancelButton.Click += (s, e) => Close(false);

                buttonPanel.Children.Add(okButton);
                buttonPanel.Children.Add(cancelButton);

                grid.Children.Add(textBlock);
                grid.Children.Add(buttonPanel);

                Content = grid;
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "MessageBoxWindow.cs"), msgWindowCs, SourceFileType.ProjectFile));

        // 對話方塊元件類別：OpenFileDialog.cs, SaveFileDialog.cs, MessageBox.cs
        var openFileDialogCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 開啟檔案對話方塊元件。
        /// </summary>
        public class OpenFileDialog
        {
            public string Title { get; set; } = "開啟檔案";
            public string? Filter { get; set; }
            public bool AllowMultiple { get; set; }

            public event EventHandler<string?>? FileOk;

            public string? Show()
            {
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = dialogService.ShowOpenFileDialog(Title, Filter);
                if (!string.IsNullOrEmpty(result))
                {
                    FileOk?.Invoke(this, result);
                }
                return result;
            }

            public static string? Show(string title = "開啟檔案", string? filter = null)
            {
                var dlg = new OpenFileDialog { Title = title, Filter = filter };
                return dlg.Show();
            }

            public async Task<string?> ShowAsync()
            {
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = await dialogService.ShowOpenFileDialogAsync(Title, Filter);
                if (!string.IsNullOrEmpty(result))
                {
                    FileOk?.Invoke(this, result);
                }
                return result;
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "OpenFileDialog.cs"), openFileDialogCs, SourceFileType.ProjectFile));

        var saveFileDialogCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 儲存檔案對話方塊元件。
        /// </summary>
        public class SaveFileDialog
        {
            public string Title { get; set; } = "儲存檔案";
            public string? DefaultExtension { get; set; }
            public string? Filter { get; set; }

            public event EventHandler<string?>? FileOk;

            public string? Show(string? defaultFileName = null)
            {
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = dialogService.ShowSaveFileDialog(Title, defaultFileName ?? "Untitled", DefaultExtension, Filter);
                if (!string.IsNullOrEmpty(result))
                {
                    FileOk?.Invoke(this, result);
                }
                return result;
            }

            public static string? Show(string defaultFileName = "Untitled", string title = "儲存檔案", string? filter = null)
            {
                var dlg = new SaveFileDialog { Title = title, Filter = filter };
                return dlg.Show(defaultFileName);
            }

            public async Task<string?> ShowAsync(string? defaultFileName = null)
            {
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = await dialogService.ShowSaveFileDialogAsync(Title, defaultFileName ?? "Untitled", DefaultExtension, Filter);
                if (!string.IsNullOrEmpty(result))
                {
                    FileOk?.Invoke(this, result);
                }
                return result;
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "SaveFileDialog.cs"), saveFileDialogCs, SourceFileType.ProjectFile));

        var messageBoxCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 訊息方塊 (MessageBox) 元件。
        /// </summary>
        public class MessageBox
        {
            public string Title { get; set; } = "提示";
            public string Message { get; set; } = string.Empty;

            public event EventHandler<bool?>? Confirmed;

            public bool? Show()
            {
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = dialogService.ShowMessageBox(Message, Title);
                Confirmed?.Invoke(this, result);
                return result;
            }

            public static bool? Show(string message, string title = "提示")
            {
                var msgBox = new MessageBox { Message = message, Title = title };
                return msgBox.Show();
            }

            public async Task<bool?> ShowAsync(string? message = null, string? title = null)
            {
                var msg = message ?? Message;
                var ttl = title ?? Title;
                var dialogService = App.Services?.GetService<IDialogService>() ?? new DialogService();
                var result = await dialogService.ShowMessageBoxAsync(msg, ttl);
                Confirmed?.Invoke(this, result);
                return result;
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "MessageBox.cs"), messageBoxCs, SourceFileType.ProjectFile));

        // 日誌模型與服務：LogEntry.cs, ConsoleRedirectWriter.cs, InMemoryLogService.cs, InMemoryLoggerProvider.cs
        var logEntryCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 結構化除錯日誌條目。
        /// </summary>
        public record LogEntry(
            DateTime Timestamp,
            LogLevel Level,
            string Category,
            string Message,
            Exception? Exception = null)
        {
            public override string ToString()
            {
                var lvl = Level switch
                {
                    LogLevel.Trace => "[TRC]",
                    LogLevel.Debug => "[DBG]",
                    LogLevel.Information => "[INF]",
                    LogLevel.Warning => "[WRN]",
                    LogLevel.Error => "[ERR]",
                    LogLevel.Critical => "[CRT]",
                    _ => "[LOG]"
                };
                var ex = Exception is not null ? $" | Exception: {Exception.Message}" : string.Empty;
                return $"[{Timestamp:HH:mm:ss}] {lvl} [{Category}] {Message}{ex}";
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "LogEntry.cs"), logEntryCs, SourceFileType.ProjectFile));

        var consoleRedirectWriterCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 自訂 TextWriter，攔截標準輸出並重定向至 InMemoryLogService。
        /// </summary>
        public sealed class ConsoleRedirectWriter : TextWriter
        {
            private readonly InMemoryLogService _logService;
            private readonly string _category;
            private readonly LogLevel _logLevel;
            private readonly TextWriter? _originalOut;
            private readonly StringBuilder _buffer = new();

            public ConsoleRedirectWriter(InMemoryLogService logService, string category = "Console", LogLevel logLevel = LogLevel.Information, TextWriter? originalOut = null)
            {
                _logService = logService ?? throw new ArgumentNullException(nameof(logService));
                _category = category;
                _logLevel = logLevel;
                _originalOut = originalOut;
            }

            public override Encoding Encoding => Encoding.UTF8;

            public override void Write(char value)
            {
                _originalOut?.Write(value);
                if (value == '\n')
                {
                    FlushBuffer();
                }
                else if (value != '\r')
                {
                    _buffer.Append(value);
                }
            }

            public override void Write(string? value)
            {
                _originalOut?.Write(value);
                if (string.IsNullOrEmpty(value)) return;

                if (value.Contains('\n'))
                {
                    _buffer.Append(value);
                    FlushBuffer();
                }
                else
                {
                    _buffer.Append(value);
                }
            }

            public override void WriteLine(string? value)
            {
                _originalOut?.WriteLine(value);
                if (!string.IsNullOrEmpty(value))
                {
                    _buffer.Append(value);
                }
                FlushBuffer();
            }

            public override void Flush()
            {
                _originalOut?.Flush();
                FlushBuffer();
            }

            private void FlushBuffer()
            {
                if (_buffer.Length == 0) return;
                var message = _buffer.ToString();
                _buffer.Clear();
                _logService.AddLog(_logLevel, _category, message, null);
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "ConsoleRedirectWriter.cs"), consoleRedirectWriterCs, SourceFileType.ProjectFile));

        var inMemoryLogServiceCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 跨平台執行緒安全記憶體日誌服務。
        /// </summary>
        public sealed class InMemoryLogService
        {
            public ObservableCollection<LogEntry> Logs { get; } = [];

            public void AddLog(LogLevel level, string category, string message, Exception? exception = null)
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    if (Logs.Count > 1000) Logs.RemoveAt(0);
                    Logs.Add(new LogEntry(DateTime.Now, level, category, message, exception));
                }
                else
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (Logs.Count > 1000) Logs.RemoveAt(0);
                        Logs.Add(new LogEntry(DateTime.Now, level, category, message, exception));
                    });
                }
            }

            public void Clear()
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    Logs.Clear();
                }
                else
                {
                    Dispatcher.UIThread.Post(Logs.Clear);
                }
            }

            /// <summary>
            /// 重定向標準輸出 (Console.Out / Console.Error) 至記憶體日誌服務。
            /// </summary>
            public void RedirectStandardOutput()
            {
                var outWriter = new ConsoleRedirectWriter(this, "Console.Out", LogLevel.Information, Console.Out);
                var errWriter = new ConsoleRedirectWriter(this, "Console.Error", LogLevel.Error, Console.Error);
                Console.SetOut(outWriter);
                Console.SetError(errWriter);
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "InMemoryLogService.cs"), inMemoryLogServiceCs, SourceFileType.ProjectFile));

        var inMemoryLoggerProviderCs = $$"""
        // <auto-generated />
        #nullable enable

        namespace {{project.RootNamespace}}.Services;

        /// <summary>
        /// 提供記憶體 Logger 之 ILoggerProvider 實作。
        /// </summary>
        public sealed class InMemoryLoggerProvider : ILoggerProvider
        {
            private readonly InMemoryLogService _logService;

            public InMemoryLoggerProvider(InMemoryLogService logService)
            {
                _logService = logService ?? throw new ArgumentNullException(nameof(logService));
            }

            public ILogger CreateLogger(string categoryName) => new InMemoryLogger(categoryName, _logService);

            public void Dispose() { }
        }

        /// <summary>
        /// 攔截日誌輸出並轉導至 InMemoryLogService。
        /// </summary>
        public sealed class InMemoryLogger : ILogger
        {
            private readonly string _categoryName;
            private readonly InMemoryLogService _logService;

            public InMemoryLogger(string categoryName, InMemoryLogService logService)
            {
                _categoryName = categoryName;
                _logService = logService;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var message = formatter(state, exception);
                _logService.AddLog(logLevel, _categoryName, message, exception);
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "InMemoryLoggerProvider.cs"), inMemoryLoggerProviderCs, SourceFileType.ProjectFile));

        var allNodesInProject = project.Documents.SelectMany(d => AstTreeOperations.Flatten(d.RootNode)).ToList();
        var hasBluetooth = allNodesInProject.Any(n => n.Type == ControlType.BluetoothClient) || allServices.Any(s => s.InterfaceName == "IBluetoothClient");
        var hasSerialPort = allNodesInProject.Any(n => n.Type == ControlType.SerialPortService) || allServices.Any(s => s.InterfaceName == "ISerialPortService");

        // 自訂 DI 服務層介面與實作：Services/*.cs (硬體通訊服務由下方豐富介面提供)
        foreach (var svc in allServices.Where(s => s.InterfaceName != "IBluetoothClient" && s.InterfaceName != "ISerialPortService" && !logicServiceInterfaces.Contains(s.InterfaceName)))
        {
            var implName = !string.IsNullOrEmpty(svc.ImplementationName)
                ? svc.ImplementationName
                : (svc.InterfaceName.StartsWith('I') ? svc.InterfaceName[1..] : $"{svc.InterfaceName}Impl");

            var ifaceCs = $$"""
            // <auto-generated />
            #nullable enable
            namespace {{project.RootNamespace}}.Services;

            public interface {{svc.InterfaceName}}
            {
                string Execute(string input);
            }
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", $"{svc.InterfaceName}.cs"), ifaceCs, SourceFileType.ProjectFile));

            var implCs = $$"""
            // <auto-generated />
            #nullable enable
            namespace {{project.RootNamespace}}.Services;

            public sealed class {{implName}} : {{svc.InterfaceName}}
            {
                public string Execute(string input) => $"Processed: {input}";
            }
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", $"{implName}.cs"), implCs, SourceFileType.ProjectFile));
        }

        // 不可視硬體通訊服務層輸出 (BluetoothClient / SerialPortService)
        if (hasBluetooth)
        {
            files.Add(new GeneratedSourceFile(
                Path.Combine(sharedDir, "Services", "IBluetoothClient.cs"),
                HardwareServicesSource.GenerateCSharpIBluetoothClient(project.RootNamespace),
                SourceFileType.ProjectFile));

            files.Add(new GeneratedSourceFile(
                Path.Combine(sharedDir, "Services", "BluetoothClient.cs"),
                HardwareServicesSource.GenerateCSharpBluetoothClient(project.RootNamespace),
                SourceFileType.ProjectFile));
        }

        if (hasSerialPort)
        {
            files.Add(new GeneratedSourceFile(
                Path.Combine(sharedDir, "Services", "ISerialPortService.cs"),
                HardwareServicesSource.GenerateCSharpISerialPortService(project.RootNamespace),
                SourceFileType.ProjectFile));

            files.Add(new GeneratedSourceFile(
                Path.Combine(sharedDir, "Services", "SerialPortService.cs"),
                HardwareServicesSource.GenerateCSharpSerialPortService(project.RootNamespace),
                SourceFileType.ProjectFile));
        }

        // 依序生成所有表單之 Views 與 ViewModels
        foreach (var doc in project.Documents)
        {
            var effectiveDoc = doc with { RootNamespace = project.RootNamespace };
            var genResult = _codeGenerator.GenerateAll(effectiveDoc);
            var viewFile = genResult.Files.FirstOrDefault(f => f.FileType == SourceFileType.View);
            if (viewFile is not null)
            {
                files.Add(new GeneratedSourceFile(
                    Path.Combine(sharedDir, "Views", viewFile.FileName),
                    viewFile.Content,
                    SourceFileType.View));
            }

            var vmFile = genResult.Files.FirstOrDefault(f => f.FileType == SourceFileType.ViewModel);
            if (vmFile is not null && effectiveDoc.ArchitectureMode != ArchitectureMode.CodeBehind)
            {
                files.Add(new GeneratedSourceFile(
                    Path.Combine(sharedDir, "ViewModels", vmFile.FileName),
                    vmFile.Content,
                    SourceFileType.ViewModel));
            }
        }

        // ==========================================
        // 3. 桌面端宿主專案：src/{ProjectName}.Desktop/
        // ==========================================
        var desktopCsprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>WinExe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <ImplicitUsings>enable</ImplicitUsings>
            <LangVersion>latest</LangVersion>
            <RootNamespace>{project.RootNamespace}.Desktop</RootNamespace>
            <NoWarn>$(NoWarn);NU1903;CS8618</NoWarn>
          </PropertyGroup>

          <ItemGroup>
            <ProjectReference Include="../{sharedProjectName}/{sharedProjectName}.csproj" />
            <PackageReference Include="Avalonia.Desktop" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
          </ItemGroup>
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, $"{desktopProjectName}.csproj"), desktopCsprojContent, SourceFileType.ProjectFile));

        var desktopGlobalUsingsCs = $$"""
        // <auto-generated />
        global using System;
        global using Avalonia;
        global using {{project.RootNamespace}};
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "GlobalUsings.cs"), desktopGlobalUsingsCs, SourceFileType.ProjectFile));

        var desktopWinNavCs = $$"""
        // <auto-generated />
        #nullable enable
        using System.Threading.Tasks;
        using Avalonia.Controls;
        using {{project.RootNamespace}}.Services;

        namespace {{project.RootNamespace}}.Desktop.Services;

        /// <summary>
        /// 桌面端獨立視窗與強制回應對話框導覽服務實作。
        /// </summary>
        public sealed class DesktopWindowNavigationService : IWindowNavigationService
        {
            public void ShowWindow(Control view, string title, object? parameter = null)
            {
                var window = new Window
                {
                    Title = title,
                    Content = view,
                    Width = 800,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                var owner = App.GetMainWindow();
                if (owner is not null)
                    window.Show(owner);
                else
                    window.Show();
            }

            public Task ShowDialogAsync(Control view, string title, object? parameter = null)
            {
                var window = new Window
                {
                    Title = title,
                    Content = view,
                    Width = 800,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                var owner = App.GetMainWindow();
                if (owner is not null)
                {
                    return window.ShowDialog(owner);
                }
                var tcs = new TaskCompletionSource();
                window.Closed += (_, _) => tcs.TrySetResult();
                window.Show();
                return tcs.Task;
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "Services", "DesktopWindowNavigationService.cs"), desktopWinNavCs, SourceFileType.ProjectFile));

        var desktopProgramCs = $$"""
        // <auto-generated />
        #nullable enable
        using Microsoft.Extensions.DependencyInjection;
        using {{project.RootNamespace}}.Desktop.Services;
        using {{project.RootNamespace}}.Services;

        namespace {{project.RootNamespace}}.Desktop;

        internal static class Program
        {
            [STAThread]
            public static void Main(string[] args) =>
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

            public static AppBuilder BuildAvaloniaApp()
            {
                App.ConfigurePlatformServices = services =>
                    services.AddSingleton<IWindowNavigationService, DesktopWindowNavigationService>();
                return AppBuilder.Configure<App>()
                    .UsePlatformDetect()
                    .WithInterFont()
                    .LogToTrace();
            }
        }
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "Program.cs"), desktopProgramCs, SourceFileType.ProjectFile));

        // ==========================================
        // 4. 行動端宿主專案：src/{ProjectName}.Android/ (可選)
        // ==========================================
        if (options.IncludeMobileProject)
        {
            var androidCsprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0-android</TargetFramework>
                <SupportedOSPlatformVersion>21</SupportedOSPlatformVersion>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
                <RootNamespace>{project.RootNamespace}.Android</RootNamespace>
                <ApplicationId>com.afg.{baseProjectName.ToLowerInvariant()}</ApplicationId>
                <ApplicationVersion>1</ApplicationVersion>
                <ApplicationDisplayVersion>1.0</ApplicationDisplayVersion>
                <AndroidPackageFormat>apk</AndroidPackageFormat>
                <RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>
                <PublishTrimmed>false</PublishTrimmed>
                <RunAOTCompilation>false</RunAOTCompilation>
                <AndroidEnablePreBuildValidation>true</AndroidEnablePreBuildValidation>
                <NoWarn>$(NoWarn);NU1903;XA4211</NoWarn>
              </PropertyGroup>

              <ItemGroup>
                <ProjectReference Include="../{sharedProjectName}/{sharedProjectName}.csproj" />
                <PackageReference Include="Avalonia.Android" Version="{PackageVersions.Avalonia}" />
                <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
              </ItemGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, $"{androidProjectName}.csproj"), androidCsprojContent, SourceFileType.ProjectFile));

            var androidGlobalUsingsCs = $$"""
            // <auto-generated />
            global using System;
            global using Android.App;
            global using Android.Content.PM;
            global using Android.OS;
            global using Avalonia;
            global using Avalonia.Android;
            global using {{project.RootNamespace}};
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "GlobalUsings.cs"), androidGlobalUsingsCs, SourceFileType.ProjectFile));

            var mainActivityCs = $$"""
            // <auto-generated />
            #nullable enable

            namespace {{project.RootNamespace}}.Android;

            [Activity(
                Label = "{{project.Title}}",
                Theme = "@style/MyTheme.NoActionBar",
                Icon = "@drawable/icon",
                MainLauncher = true,
                ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
            public class MainActivity : AvaloniaMainActivity<App>
            {
                protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
                {
                    return base.CustomizeAppBuilder(builder)
                        .WithInterFont();
                }
            }
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "MainActivity.cs"), mainActivityCs, SourceFileType.ProjectFile));

            var stylesXml = """
            <?xml version="1.0" encoding="utf-8" ?>
            <resources>
              <style name="MyTheme.NoActionBar" parent="Theme.AppCompat.DayNight.NoActionBar">
                <item name="android:windowNoTitle">true</item>
                <item name="android:windowActionBar">false</item>
                <item name="android:windowFullscreen">false</item>
                <item name="android:fitsSystemWindows">true</item>
              </style>
            </resources>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "values", "styles.xml"), stylesXml, SourceFileType.ProjectFile));

            var iconXml = """
            <?xml version="1.0" encoding="utf-8"?>
            <vector xmlns:android="http://schemas.android.com/apk/res/android"
                android:width="48dp"
                android:height="48dp"
                android:viewportWidth="48"
                android:viewportHeight="48">
              <path
                  android:fillColor="#3B82F6"
                  android:pathData="M24,4C12.95,4 4,12.95 4,24s8.95,20 20,20 20,-8.95 20,-20S35.05,4 24,4z"/>
            </vector>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "drawable", "icon.xml"), iconXml, SourceFileType.ProjectFile));

            var androidManifestXml = $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <manifest xmlns:android="http://schemas.android.com/apk/res/android"
                      package="com.afg.{{baseProjectName.ToLowerInvariant()}}"
                      android:versionCode="1"
                      android:versionName="1.0">
              <uses-sdk android:minSdkVersion="21" android:targetSdkVersion="34" />
              <application android:label="{{project.Title}}" android:icon="@drawable/icon" android:theme="@style/MyTheme.NoActionBar" />
            </manifest>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "AndroidManifest.xml"), androidManifestXml, SourceFileType.ProjectFile));
        }

        return files.ToImmutableList();
    }

    /// <summary>
    /// 將完整專案檔案寫出至本機資料夾，並自動建立分層子資料夾階層。
    /// </summary>
    public async Task ExportToFolderAsync(FormDocument document, string destinationDirectory, ProjectExportOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        await ExportMultiFormToFolderAsync(FormProjectDefinition.FromSingleDocument(document), destinationDirectory, options, cancellationToken);
    }

    /// <summary>
    /// 將多表單專案檔案寫出至本機資料夾，並自動建立分層子資料夾階層（具備目錄穿越安全防護）。
    /// </summary>
    public async Task ExportMultiFormToFolderAsync(FormProjectDefinition project, string destinationDirectory, ProjectExportOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);

        var fullDestinationDir = Path.GetFullPath(destinationDirectory);
        if (!Directory.Exists(fullDestinationDir))
        {
            Directory.CreateDirectory(fullDestinationDir);
        }

        var files = GenerateMultiFormProject(project, options);
        foreach (var file in files)
        {
            var fullFilePath = Path.GetFullPath(Path.Combine(fullDestinationDir, file.FileName));
            if (!fullFilePath.StartsWith(fullDestinationDir, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"檢測到潛在的路徑穿越 (Path Traversal) 非法檔案路徑：{file.FileName}");
            }

            var fileDir = Path.GetDirectoryName(fullFilePath);
            if (!string.IsNullOrEmpty(fileDir) && !Directory.Exists(fileDir))
            {
                Directory.CreateDirectory(fileDir);
            }

            await File.WriteAllTextAsync(fullFilePath, file.Content, Encoding.UTF8, cancellationToken);
        }

        // 自動複製 PictureBox / MediaPlayer 相對路徑實體資源至 .Shared/Assets/ 資料夾
        var rawProjectName = string.IsNullOrWhiteSpace(options?.CustomProjectName) ? project.ProjectName : options.CustomProjectName;
        var baseProjectName = SanitizeProjectName(rawProjectName);
        var sharedAssetsDir = Path.Combine(fullDestinationDir, "src", $"{baseProjectName}.Shared", "Assets");

        var mediaAndPictureNodes = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Where(n => n.Type is ControlType.PictureBox or ControlType.Image or ControlType.MediaPlayer)
            .ToList();

        foreach (var mediaNode in mediaAndPictureNodes)
        {
            if (mediaNode.UseRelativePath && !string.IsNullOrWhiteSpace(mediaNode.Source))
            {
                var sourcePath = mediaNode.Source.Trim();
                var resolvedSourcePath = File.Exists(sourcePath)
                    ? sourcePath
                    : (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), sourcePath))
                        ? Path.Combine(Directory.GetCurrentDirectory(), sourcePath)
                        : (File.Exists(Path.Combine(AppContext.BaseDirectory, sourcePath))
                            ? Path.Combine(AppContext.BaseDirectory, sourcePath)
                            : null));

                if (resolvedSourcePath != null)
                {
                    if (!Directory.Exists(sharedAssetsDir))
                    {
                        Directory.CreateDirectory(sharedAssetsDir);
                    }
                    var targetAssetFile = Path.Combine(sharedAssetsDir, Path.GetFileName(resolvedSourcePath.Replace('\\', '/')));
                    File.Copy(resolvedSourcePath, targetAssetFile, overwrite: true);
                }
            }
        }

        // 自動複製 FormDocument.Icon 實體圖示至 .Shared/Assets/ 資料夾
        foreach (var doc in project.Documents)
        {
            if (!string.IsNullOrWhiteSpace(doc.Icon))
            {
                var iconPath = doc.Icon.Trim();
                var resolvedIconPath = File.Exists(iconPath)
                    ? iconPath
                    : (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), iconPath))
                        ? Path.Combine(Directory.GetCurrentDirectory(), iconPath)
                        : (File.Exists(Path.Combine(AppContext.BaseDirectory, iconPath))
                            ? Path.Combine(AppContext.BaseDirectory, iconPath)
                            : null));

                if (resolvedIconPath != null)
                {
                    if (!Directory.Exists(sharedAssetsDir))
                    {
                        Directory.CreateDirectory(sharedAssetsDir);
                    }
                    var targetAssetFile = Path.Combine(sharedAssetsDir, Path.GetFileName(resolvedIconPath.Replace('\\', '/')));
                    File.Copy(resolvedIconPath, targetAssetFile, overwrite: true);
                }
            }
        }
    }

    /// <summary>
    /// 生成包含 F# 專案檔 (.fsproj)、.Shared 核心與 .Desktop 桌面宿主之完整 F# 方案檔案集合。
    /// </summary>
    public IReadOnlyList<GeneratedSourceFile> GenerateFSharpProject(FormProjectDefinition project, ProjectExportOptions options)
    {
        var files = new List<GeneratedSourceFile>();
        var rawProjectName = string.IsNullOrWhiteSpace(options.CustomProjectName) ? project.ProjectName : options.CustomProjectName;
        var baseProjectName = SanitizeProjectName(rawProjectName);

        var sharedProjectName = $"{baseProjectName}.Shared";
        var desktopProjectName = $"{baseProjectName}.Desktop";
        var androidProjectName = $"{baseProjectName}.Android";

        var sharedDir = Path.Combine("src", sharedProjectName);
        var desktopDir = Path.Combine("src", desktopProjectName);
        var androidDir = Path.Combine("src", androidProjectName);

        // 1. 方案檔 (.slnx)
        var slnxBuilder = new StringBuilder();
        slnxBuilder.AppendLine("<Solution>");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{sharedProjectName}/{sharedProjectName}.fsproj\" />");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{desktopProjectName}/{desktopProjectName}.fsproj\" />");
        if (options.IncludeMobileProject)
        {
            slnxBuilder.AppendLine($"  <Project Path=\"src/{androidProjectName}/{androidProjectName}.csproj\" />");
        }

        var fsprojProjectReferences = new StringBuilder();
        var fsharpLogicRegistrations = new StringBuilder();
        var fsharpLogicCompileItems = new StringBuilder();
        ProcessLogicServicesFSharp(project, baseProjectName, sharedProjectName, sharedDir, slnxBuilder, fsharpLogicCompileItems, fsprojProjectReferences, fsharpLogicRegistrations, files);

        slnxBuilder.AppendLine("</Solution>");
        files.Add(new GeneratedSourceFile($"{baseProjectName}.slnx", slnxBuilder.ToString().TrimEnd(), SourceFileType.SolutionFile));

        // .gitignore
        var gitignoreContent = """
        ## Visual Studio & .NET
        .vs/
        [Bb]in/
        [Oo]bj/
        *.user
        *.suo
        """;
        files.Add(new GeneratedSourceFile(".gitignore", gitignoreContent, SourceFileType.ProjectFile));

        var initialDoc = project.Documents.FirstOrDefault(d => d.ViewClassName == project.InitialFormName) ?? project.Documents[0];
        var hasDataGrid = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.DataGrid);
        var dataGridPkgRef = hasDataGrid
            ? $"\n            <PackageReference Include=\"Avalonia.Controls.DataGrid\" Version=\"{PackageVersions.Avalonia}\" />"
            : string.Empty;
        var fsHasSerialPort = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.SerialPortService) ||
            project.Documents.SelectMany(d => d.InjectedServices).Any(s => s.InterfaceName == "ISerialPortService");
        var fsSerialPortPkgRef = fsHasSerialPort
            ? $"\n            <PackageReference Include=\"System.IO.Ports\" Version=\"{PackageVersions.SystemIoPorts}\" />"
            : string.Empty;

        // 2. .Shared 專案 (.fsproj)
        var fsprojCompileItems = new StringBuilder();
        fsprojCompileItems.AppendLine("    <Compile Include=\"Config.fs\" />");
        fsprojCompileItems.AppendLine("    <Compile Include=\"Helpers/BitmapHelper.fs\" />");
        fsprojCompileItems.AppendLine("    <Compile Include=\"Controls/MediaPlayerControl.fs\" />");
        fsprojCompileItems.AppendLine("    <Compile Include=\"Services/INavigationService.fs\" />");
        fsprojCompileItems.AppendLine("    <Compile Include=\"Services/PlatformServices.fs\" />");
        if (fsharpLogicCompileItems.Length > 0)
        {
            fsprojCompileItems.Append(fsharpLogicCompileItems);
        }

        foreach (var doc in project.Documents)
        {
            if (doc.ArchitectureMode != ArchitectureMode.CodeBehind)
            {
                fsprojCompileItems.AppendLine($"    <Compile Include=\"ViewModels/{doc.ViewModelClassName}.fs\" />");
            }
            fsprojCompileItems.AppendLine($"    <Compile Include=\"Views/{doc.ViewClassName}.fs\" />");
        }
        fsprojCompileItems.AppendLine("    <Compile Include=\"App.fs\" />");

        var sharedFsprojProjRefsXml = fsprojProjectReferences.Length > 0
            ? $"\n          <ItemGroup>\n{fsprojProjectReferences.ToString().TrimEnd()}\n          </ItemGroup>"
            : string.Empty;

        var sharedFsprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <NoWarn>$(NoWarn);FS3261;FS3262;FS3263;FS1183;FS0020;3261;3262;3263;1183;0020</NoWarn>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Avalonia" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Themes.Fluent" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />{dataGridPkgRef}{fsSerialPortPkgRef}
            <PackageReference Include="CommunityToolkit.Mvvm" Version="{PackageVersions.CommunityToolkitMvvm}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
            <PackageReference Include="Microsoft.Extensions.Logging" Version="{PackageVersions.MicrosoftExtensionsLogging}" />
          </ItemGroup>

          <ItemGroup>
            <AvaloniaResource Include="Assets/**" />
            <None Update="Assets/**" CopyToOutputDirectory="PreserveNewest" />
          </ItemGroup>{sharedFsprojProjRefsXml}

          <ItemGroup>
        {fsprojCompileItems.ToString().TrimEnd()}
          </ItemGroup>
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, $"{sharedProjectName}.fsproj"), sharedFsprojContent, SourceFileType.ProjectFile));

        // Config.fs
        var configFs = $"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {project.RootNamespace}

        module Config =
            let [<Literal>] AppTitle = "{project.Title}"
            let [<Literal>] Version = "1.0.0"
            let [<Literal>] DefaultWindowWidth = {initialDoc.CanvasWidth.ToString(CultureInfo.InvariantCulture)}
            let [<Literal>] DefaultWindowHeight = {initialDoc.CanvasHeight.ToString(CultureInfo.InvariantCulture)}
            let [<Literal>] CanResize = {(initialDoc.CanResize ? "true" : "false")}
            let [<Literal>] Topmost = {(initialDoc.Topmost ? "true" : "false")}
            let [<Literal>] ShowInTaskbar = {(initialDoc.ShowInTaskbar ? "true" : "false")}
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Config.fs"), configFs, SourceFileType.ProjectFile));

        // Helpers/BitmapHelper.fs
        var bitmapHelperFs = $$"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {{project.RootNamespace}}.Helpers

        open System
        open System.IO
        open System.Net.Http
        open Avalonia
        open Avalonia.Media
        open Avalonia.Media.Imaging
        open Avalonia.Platform

        module BitmapHelper =
            let CreateInitializedBitmap(width: float, height: float, backgroundColor: Color) : WriteableBitmap =
                let w = int (max 1.0 width)
                let h = int (max 1.0 height)
                let dpi = Vector(96.0, 96.0)
                let wb = new WriteableBitmap(PixelSize(w, h), dpi, Nullable PixelFormat.Bgra8888, Nullable AlphaFormat.Premul)
                use fb = wb.Lock()
                let totalBytes = fb.RowBytes * h
                let buffer = Array.create totalBytes 0uy
                let cB = backgroundColor.B
                let cG = backgroundColor.G
                let cR = backgroundColor.R
                let cA = backgroundColor.A
                for y = 0 to h - 1 do
                    let rowOffset = y * fb.RowBytes
                    for x = 0 to w - 1 do
                        let offset = rowOffset + (x * 4)
                        buffer.[offset + 0] <- cB
                        buffer.[offset + 1] <- cG
                        buffer.[offset + 2] <- cR
                        buffer.[offset + 3] <- cA
                System.Runtime.InteropServices.Marshal.Copy(buffer, 0, fb.Address, totalBytes)
                wb

            let LoadBitmap(pathOrUri: string) : Bitmap =
                if String.IsNullOrWhiteSpace(pathOrUri) then null
                else
                    let trimmed = pathOrUri.Trim()
                    if File.Exists(trimmed) then
                        try new Bitmap(trimmed) with _ -> null
                    elif trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) then
                        try
                            use client = new HttpClient(Timeout = TimeSpan.FromSeconds(10.0))
                            let bytes = client.GetByteArrayAsync(trimmed).GetAwaiter().GetResult()
                            use ms = new MemoryStream(bytes)
                            new Bitmap(ms)
                        with _ -> null
                    elif trimmed.StartsWith("avares://", StringComparison.OrdinalIgnoreCase) then
                        try
                            let uri = Uri(trimmed)
                            if AssetLoader.Exists(uri) then
                                use stream = AssetLoader.Open(uri)
                                new Bitmap(stream)
                            else
                                let resPath = uri.AbsolutePath.TrimStart('/')
                                let baseDir = AppContext.BaseDirectory
                                let cand1 = Path.Combine(baseDir, resPath)
                                let cand2 = Path.Combine(baseDir, "Assets", Path.GetFileName(resPath))
                                if File.Exists(cand1) then new Bitmap(cand1)
                                elif File.Exists(cand2) then new Bitmap(cand2)
                                else null
                        with _ -> null
                    else
                        let baseDir = AppContext.BaseDirectory
                        let cand1 = Path.Combine(baseDir, trimmed)
                        let cand2 = Path.Combine(baseDir, "Assets", Path.GetFileName(trimmed))
                        if File.Exists(cand1) then new Bitmap(cand1)
                        elif File.Exists(cand2) then new Bitmap(cand2)
                        else null
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Helpers", "BitmapHelper.fs"), bitmapHelperFs, SourceFileType.ProjectFile));

        // Controls/MediaPlayerControl.fs
        var mediaPlayerFs = $$"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {{project.RootNamespace}}.Controls

        open System
        open System.IO
        open Avalonia
        open Avalonia.Controls
        open Avalonia.Layout
        open Avalonia.Media
        open Avalonia.Media.Imaging
        open Avalonia.Threading
        open {{project.RootNamespace}}.Helpers

        type MediaState =
            | Stopped = 0
            | Playing = 1
            | Paused = 2
            | Buffering = 3
            | Error = 4

        [<AllowNullLiteral>]
        type MediaPlayerControl() as this =
            inherit UserControl()

            static let s_sourceProperty = AvaloniaProperty.Register<MediaPlayerControl, string>("Source")
            static let s_autoPlayProperty = AvaloniaProperty.Register<MediaPlayerControl, bool>("AutoPlay", false)
            static let s_isLoopingProperty = AvaloniaProperty.Register<MediaPlayerControl, bool>("IsLooping", false)
            static let s_volumeProperty = AvaloniaProperty.Register<MediaPlayerControl, float>("Volume", 1.0)
            static let s_positionProperty = AvaloniaProperty.Register<MediaPlayerControl, TimeSpan>("Position", TimeSpan.Zero)
            static let s_durationProperty = AvaloniaProperty.Register<MediaPlayerControl, TimeSpan>("Duration", TimeSpan.FromSeconds(10.0))
            static let s_stateProperty = AvaloniaProperty.Register<MediaPlayerControl, MediaState>("State", MediaState.Stopped)
            static let s_currentFrameProperty = AvaloniaProperty.Register<MediaPlayerControl, IImage>("CurrentFrame")
            static let s_speedRatioProperty = AvaloniaProperty.Register<MediaPlayerControl, float>("SpeedRatio", 1.0)

            let _mediaOpened = Event<EventHandler, EventArgs>()
            let _mediaEnded = Event<EventHandler, EventArgs>()
            let _frameCaptured = Event<EventHandler<Bitmap>, Bitmap>()
            let _playbackTimer = new DispatcherTimer(Interval = TimeSpan.FromMilliseconds(50.0))
            let _frameImage = new Image(HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch)
            let _titleTextBlock = new TextBlock(Text = "▶ Media Player", Foreground = (Color.Parse("#F4F4F5") |> SolidColorBrush), FontSize = 13.0, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center)
            let _btnPlayPause = new Button(Content = "▶", FontSize = 11.0, Padding = Thickness(6.0, 2.0))
            let _btnStop = new Button(Content = "⏹", FontSize = 11.0, Padding = Thickness(6.0, 2.0))
            let _timeTextBlock = new TextBlock(Text = "00:00 / 00:10", FontSize = 10.0, Foreground = (Color.Parse("#A1A1AA") |> SolidColorBrush), VerticalAlignment = VerticalAlignment.Center, Margin = Thickness(6.0, 0.0, 6.0, 0.0))
            let _seekSlider = new Slider(Minimum = 0.0, Maximum = 100.0, Value = 0.0, VerticalAlignment = VerticalAlignment.Center)

            do
                this.Background <- Color.Parse("#09090B") |> SolidColorBrush
                this.ClipToBounds <- true

                _btnPlayPause.Click.Add(fun _ -> if this.State = MediaState.Playing then this.Pause() else this.Play())
                _btnStop.Click.Add(fun _ -> this.Stop())

                let controlsGrid = new Grid()
                controlsGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
                controlsGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))
                controlsGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Star))
                controlsGrid.ColumnDefinitions.Add(ColumnDefinition(GridLength.Auto))

                Grid.SetColumn(_btnPlayPause, 0)
                Grid.SetColumn(_btnStop, 1)
                Grid.SetColumn(_seekSlider, 2)
                Grid.SetColumn(_timeTextBlock, 3)

                controlsGrid.Children.Add(_btnPlayPause)
                controlsGrid.Children.Add(_btnStop)
                controlsGrid.Children.Add(_seekSlider)
                controlsGrid.Children.Add(_timeTextBlock)

                let controlsBar = new Border(
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = (Color.Parse("#D918181B") |> SolidColorBrush),
                    BorderBrush = (Color.Parse("#27272A") |> SolidColorBrush),
                    BorderThickness = Thickness(0.0, 1.0, 0.0, 0.0),
                    Padding = Thickness(8.0, 4.0),
                    Child = controlsGrid
                )

                let hudPanel = new StackPanel(HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center)
                hudPanel.Children.Add(_titleTextBlock)

                let mainGrid = new Grid()
                mainGrid.Children.Add(_frameImage)
                mainGrid.Children.Add(hudPanel)
                mainGrid.Children.Add(controlsBar)
                this.Content <- mainGrid

                _playbackTimer.Tick.Add(fun _ ->
                    if this.State = MediaState.Playing then
                        let newPos = this.Position + TimeSpan.FromMilliseconds(50.0)
                        if this.Duration > TimeSpan.Zero && newPos >= this.Duration then
                            if this.IsLooping then
                                this.Position <- TimeSpan.Zero
                            else
                                this.Position <- this.Duration
                                this.Stop()
                        else
                            this.Position <- newPos
                        this.UpdatePlaybackUi()
                )

            static member SourceProperty = s_sourceProperty
            static member AutoPlayProperty = s_autoPlayProperty
            static member IsLoopingProperty = s_isLoopingProperty
            static member VolumeProperty = s_volumeProperty
            static member PositionProperty = s_positionProperty
            static member DurationProperty = s_durationProperty
            static member StateProperty = s_stateProperty
            static member CurrentFrameProperty = s_currentFrameProperty
            static member SpeedRatioProperty = s_speedRatioProperty

            [<CLIEvent>]
            member _.MediaOpened = _mediaOpened.Publish
            [<CLIEvent>]
            member _.MediaEnded = _mediaEnded.Publish
            [<CLIEvent>]
            member _.FrameCaptured = _frameCaptured.Publish

            member this.Source
                with get() = this.GetValue(s_sourceProperty)
                and set(v: string) =
                    this.SetValue(s_sourceProperty, v) |> ignore
                    if not (String.IsNullOrWhiteSpace(v)) then
                        this.Load(v)

            member this.AutoPlay
                with get() = this.GetValue(s_autoPlayProperty)
                and set(v: bool) = this.SetValue(s_autoPlayProperty, v) |> ignore

            member this.IsLooping
                with get() = this.GetValue(s_isLoopingProperty)
                and set(v: bool) = this.SetValue(s_isLoopingProperty, v) |> ignore

            member this.Volume
                with get() = this.GetValue(s_volumeProperty)
                and set(v: float) = this.SetValue(s_volumeProperty, Math.Clamp(v, 0.0, 1.0)) |> ignore

            member this.Position
                with get() = this.GetValue(s_positionProperty)
                and set(v: TimeSpan) = this.SetValue(s_positionProperty, v) |> ignore

            member this.Duration
                with get() = this.GetValue(s_durationProperty)
                and set(v: TimeSpan) = this.SetValue(s_durationProperty, v) |> ignore

            member this.State
                with get() = this.GetValue(s_stateProperty)
                and set(v: MediaState) = this.SetValue(s_stateProperty, v) |> ignore

            member this.CurrentFrame
                with get() = this.GetValue(s_currentFrameProperty)
                and set(v: IImage) =
                    this.SetValue(s_currentFrameProperty, v) |> ignore
                    _frameImage.Source <- v

            member this.SpeedRatio
                with get() = this.GetValue(s_speedRatioProperty)
                and set(v: float) = this.SetValue(s_speedRatioProperty, Math.Clamp(v, 0.25, 4.0)) |> ignore

            member private this.FormatTime(ts: TimeSpan) =
                sprintf "%02d:%02d" (int ts.TotalMinutes) ts.Seconds

            member private this.UpdatePlaybackUi() =
                _timeTextBlock.Text <- sprintf "%s / %s" (this.FormatTime(this.Position)) (this.FormatTime(this.Duration))
                if this.Duration > TimeSpan.Zero then
                    _seekSlider.Value <- (this.Position.TotalSeconds / this.Duration.TotalSeconds) * 100.0
                match this.State with
                | MediaState.Playing -> _btnPlayPause.Content <- "⏸"
                | _ -> _btnPlayPause.Content <- "▶"

            member this.Play() =
                if this.Duration <= TimeSpan.Zero then
                    this.Duration <- TimeSpan.FromSeconds(30.0)
                this.State <- MediaState.Playing
                _playbackTimer.Start()
                this.UpdatePlaybackUi()

            member this.Pause() =
                if this.State = MediaState.Playing then
                    this.State <- MediaState.Paused
                    _playbackTimer.Stop()
                    this.UpdatePlaybackUi()

            member this.Stop() =
                this.State <- MediaState.Stopped
                _playbackTimer.Stop()
                this.Position <- TimeSpan.Zero
                this.UpdatePlaybackUi()

            member this.Seek(position: TimeSpan) =
                let clamped =
                    if position < TimeSpan.Zero then TimeSpan.Zero
                    elif this.Duration > TimeSpan.Zero && position > this.Duration then this.Duration
                    else position
                this.Position <- clamped
                this.UpdatePlaybackUi()

            member this.Seek(seconds: float) = this.Seek(TimeSpan.FromSeconds(seconds))
            member this.SetVolume(volume: float) = this.Volume <- volume
            member this.SetSpeedRatio(speed: float) = this.SpeedRatio <- speed

            member this.Load(source: string) =
                if String.IsNullOrWhiteSpace(source) then
                    this.Stop()
                    this.CurrentFrame <- null
                    _titleTextBlock.Text <- "▶ Media Player"
                else
                    let bmp = BitmapHelper.LoadBitmap(source)
                    if not (isNull bmp) then
                        this.CurrentFrame <- bmp
                    let name = Path.GetFileName(source)
                    _titleTextBlock.Text <- if String.IsNullOrWhiteSpace(name) then source else name
                    _mediaOpened.Trigger(this, EventArgs.Empty)
                    if this.AutoPlay then this.Play()

            member this.LoadAsync(source: string) : System.Threading.Tasks.Task =
                this.Load(source)
                System.Threading.Tasks.Task.CompletedTask

            member this.CaptureFrame() : Bitmap =
                let mutable captured : Bitmap = null
                match this.CurrentFrame with
                | :? Bitmap as bmp ->
                    use ms = new MemoryStream()
                    bmp.Save(ms)
                    ms.Position <- 0L
                    captured <- new Bitmap(ms)
                | _ when this.Bounds.Width > 0.0 && this.Bounds.Height > 0.0 ->
                    let rtb = new RenderTargetBitmap(PixelSize(max 1 (int this.Bounds.Width), max 1 (int this.Bounds.Height)))
                    rtb.Render(this)
                    captured <- rtb
                | _ -> ()
                _frameCaptured.Trigger(this, captured)
                captured

            member this.CaptureFrameAsync() : System.Threading.Tasks.Task<Bitmap> =
                System.Threading.Tasks.Task.FromResult(this.CaptureFrame())
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Controls", "MediaPlayerControl.fs"), mediaPlayerFs, SourceFileType.ProjectFile));

        // INavigationService.fs
        var inavFs = $"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {project.RootNamespace}.Services

        open System
        open System.Threading.Tasks
        open Avalonia.Controls

        type INavigationAware =
            abstract member OnNavigatedTo: parameter: obj -> unit

        type IWindowNavigationService =
            abstract member ShowWindow: view: Control * title: string * parameter: obj -> unit
            abstract member ShowDialogAsync: view: Control * title: string * parameter: obj -> Task

        type INavigationService =
            abstract member CanGoBack: bool
            abstract member NavigateTo: viewType: Type * parameter: obj -> unit
            abstract member NavigateTo: formName: string * parameter: obj -> unit
            abstract member NavigateTo<'TView when 'TView :> Control> : parameter: obj -> unit
            abstract member GoBack: unit -> unit
            abstract member ShowWindow: formName: string * parameter: obj -> unit
            abstract member ShowWindow<'TView when 'TView :> Control> : parameter: obj -> unit
            abstract member ShowDialogAsync: formName: string * parameter: obj -> Task
            abstract member ShowDialogAsync<'TView when 'TView :> Control> : parameter: obj -> Task
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "INavigationService.fs"), inavFs, SourceFileType.ProjectFile));

        // Services/PlatformServices.fs (日誌、對話方塊與硬體通訊服務)
        var platformServicesFs = $$"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {{project.RootNamespace}}.Services

        open System
        open System.Collections.ObjectModel
        open System.IO
        open System.Text
        open System.Threading.Tasks
        open Avalonia.Controls
        open Avalonia.Threading
        open Microsoft.Extensions.DependencyInjection
        open Microsoft.Extensions.Logging

        module internal ServiceHost =
            let mutable Services : IServiceProvider = null
            let mutable GetMainWindow : unit -> Window = fun () -> null

        type LogEntry(timestamp: DateTime, level: LogLevel, category: string, message: string, ?ex: Exception) =
            member _.Timestamp = timestamp
            member _.Level = level
            member _.Category = category
            member _.Message = message
            member _.Exception = defaultArg ex null
            override _.ToString() =
                sprintf "[%s] [%O] [%s] %s" (timestamp.ToString("HH:mm:ss")) level category message

        type InMemoryLogService() =
            let _logs = ObservableCollection<LogEntry>()
            member _.Logs = _logs
            member _.AddLog(level: LogLevel, category: string, message: string, ?ex: Exception) =
                let entry = LogEntry(DateTime.Now, level, category, message, ?ex = ex)
                if Dispatcher.UIThread.CheckAccess() then
                    if _logs.Count > 1000 then _logs.RemoveAt(0)
                    _logs.Add(entry)
                else
                    Dispatcher.UIThread.Post(fun () ->
                        if _logs.Count > 1000 then _logs.RemoveAt(0)
                        _logs.Add(entry))
            member _.Clear() =
                if Dispatcher.UIThread.CheckAccess() then _logs.Clear()
                else Dispatcher.UIThread.Post(fun () -> _logs.Clear())
            member this.RedirectStandardOutput() =
                let outWriter = new ConsoleRedirectWriter(this, "Console.Out", LogLevel.Information, Console.Out)
                let errWriter = new ConsoleRedirectWriter(this, "Console.Error", LogLevel.Error, Console.Error)
                Console.SetOut(outWriter)
                Console.SetError(errWriter)

        and ConsoleRedirectWriter(logService: InMemoryLogService, category: string, level: LogLevel, original: TextWriter) =
            inherit TextWriter()
            override _.Encoding = Encoding.UTF8
            override _.WriteLine(value: string) =
                if not (isNull original) then original.WriteLine(value)
                if not (String.IsNullOrWhiteSpace(value)) then
                    logService.AddLog(level, category, value)

        type InMemoryLogger(category: string, logService: InMemoryLogService) =
            interface ILogger with
                member _.BeginScope<'TState when 'TState : not null>(_state: 'TState) : IDisposable = null
                member _.IsEnabled(_logLevel: LogLevel) = true
                member _.Log<'TState>(logLevel: LogLevel, _eventId: EventId, state: 'TState, ex: Exception, formatter: Func<'TState, Exception, string>) =
                    if not (isNull (box formatter)) then
                        let msg = formatter.Invoke(state, ex)
                        if not (String.IsNullOrWhiteSpace(msg)) then
                            logService.AddLog(logLevel, category, msg, ex)

        type InMemoryLoggerProvider(logService: InMemoryLogService) =
            interface ILoggerProvider with
                member _.CreateLogger(categoryName: string) = InMemoryLogger(categoryName, logService) :> ILogger
                member _.Dispose() = ()

        type IDialogService =
            abstract member ShowOpenFileDialog : ?title: string * ?filter: string -> string
            abstract member ShowOpenFileDialogAsync : ?title: string * ?filter: string -> Task<string>
            abstract member ShowSaveFileDialog : ?title: string * ?defaultFileName: string * ?defaultExtension: string * ?filter: string -> string
            abstract member ShowSaveFileDialogAsync : ?title: string * ?defaultFileName: string * ?defaultExtension: string * ?filter: string -> Task<string>
            abstract member ShowMessageBox : message: string * ?title: string -> bool
            abstract member ShowMessageBoxAsync : message: string * ?title: string -> Task<bool>

        type DialogService() =
            interface IDialogService with
                member _.ShowOpenFileDialog(?title: string, ?filter: string) = null
                member _.ShowOpenFileDialogAsync(?title: string, ?filter: string) = Task.FromResult<string>(null)
                member _.ShowSaveFileDialog(?title: string, ?defaultFileName: string, ?defaultExtension: string, ?filter: string) = null
                member _.ShowSaveFileDialogAsync(?title: string, ?defaultFileName: string, ?defaultExtension: string, ?filter: string) = Task.FromResult<string>(null)
                member _.ShowMessageBox(message: string, ?title: string) = true
                member _.ShowMessageBoxAsync(message: string, ?title: string) = Task.FromResult(true)

        type OpenFileDialog() =
            let _fileOk = Event<EventHandler<string>, string>()
            member val Title = "開啟檔案" with get, set
            member val Filter : string = null with get, set
            member val AllowMultiple = false with get, set
            [<CLIEvent>]
            member _.FileOk = _fileOk.Publish
            member this.Show() : string =
                let svc = if not (isNull ServiceHost.Services) then ServiceHost.Services.GetService<IDialogService>() else DialogService() :> IDialogService
                let res = if not (isNull (box svc)) then svc.ShowOpenFileDialog(this.Title, this.Filter) else null
                if not (String.IsNullOrEmpty(res)) then _fileOk.Trigger(this, res)
                res
            member this.ShowAsync() = Task.FromResult(this.Show())

        type SaveFileDialog() =
            let _fileOk = Event<EventHandler<string>, string>()
            member val Title = "儲存檔案" with get, set
            member val DefaultExtension : string = null with get, set
            member val Filter : string = null with get, set
            [<CLIEvent>]
            member _.FileOk = _fileOk.Publish
            member this.Show(?defaultFileName: string) : string =
                let svc = if not (isNull ServiceHost.Services) then ServiceHost.Services.GetService<IDialogService>() else DialogService() :> IDialogService
                let res = if not (isNull (box svc)) then svc.ShowSaveFileDialog(this.Title, defaultArg defaultFileName "Untitled", this.DefaultExtension, this.Filter) else null
                if not (String.IsNullOrEmpty(res)) then _fileOk.Trigger(this, res)
                res
            member this.ShowAsync(?defaultFileName: string) = Task.FromResult(this.Show(?defaultFileName = defaultFileName))

        type MessageBox() =
            let _confirmed = Event<EventHandler<Nullable<bool>>, Nullable<bool>>()
            member val Title = "提示" with get, set
            member val Message = "" with get, set
            [<CLIEvent>]
            member _.Confirmed = _confirmed.Publish
            member this.Show() : Nullable<bool> =
                let svc = if not (isNull ServiceHost.Services) then ServiceHost.Services.GetService<IDialogService>() else DialogService() :> IDialogService
                let res = Nullable(if not (isNull (box svc)) then svc.ShowMessageBox(this.Message, this.Title) else true)
                _confirmed.Trigger(this, res)
                res
            member this.ShowAsync(?message: string, ?title: string) =
                this.Message <- defaultArg message this.Message
                this.Title <- defaultArg title this.Title
                Task.FromResult(this.Show())

        {{HardwareServicesSource.GenerateFSharpHardwareServices(fsHasSerialPort)}}
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "PlatformServices.fs"), platformServicesFs, SourceFileType.ProjectFile));

        // 彙整硬體服務 (F#)
        var fsHardwareNodes = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Where(n => n.Type is ControlType.BluetoothClient or ControlType.SerialPortService)
            .ToList();
        var fsExtraServices = new StringBuilder();
        if (fsHardwareNodes.Any(n => n.Type == ControlType.BluetoothClient))
            fsExtraServices.AppendLine("        services.AddSingleton<IBluetoothClient, BluetoothClient>() |> ignore");
        if (fsHardwareNodes.Any(n => n.Type == ControlType.SerialPortService))
            fsExtraServices.AppendLine("        services.AddSingleton<ISerialPortService, SerialPortService>() |> ignore");

        // ViewModels and Views
        var fsharpRegistrations = new StringBuilder();
        foreach (var doc in project.Documents)
        {
            var effectiveDoc = doc with { RootNamespace = project.RootNamespace };
            var viewRes = _fsharpViewGenerator.Generate(effectiveDoc);
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Views", viewRes.FileName), viewRes.Content, SourceFileType.View));

            if (effectiveDoc.ArchitectureMode != ArchitectureMode.CodeBehind)
            {
                var vmRes = _fsharpViewModelGenerator.Generate(effectiveDoc);
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "ViewModels", vmRes.FileName), vmRes.Content, SourceFileType.ViewModel));

                fsharpRegistrations.AppendLine($"        services.AddTransient<{effectiveDoc.ViewModelClassName}>() |> ignore");
                fsharpRegistrations.AppendLine($"        services.AddTransient<{effectiveDoc.ViewClassName}>(fun sp ->");
                fsharpRegistrations.AppendLine($"            let view = {effectiveDoc.ViewClassName}()");
                fsharpRegistrations.AppendLine($"            view.DataContext <- sp.GetRequiredService<{effectiveDoc.ViewModelClassName}>()");
                fsharpRegistrations.AppendLine("            view) |> ignore");
            }
            else
            {
                fsharpRegistrations.AppendLine($"        services.AddTransient<{effectiveDoc.ViewClassName}>() |> ignore");
            }
        }

        var dataGridStyleFs = hasDataGrid
            ? "\n        let dgUri = Uri(\"avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml\")\n        let dgStyle = Avalonia.Markup.Xaml.Styling.StyleInclude(dgUri)\n        dgStyle.Source <- dgUri\n        this.Styles.Add(dgStyle)"
            : string.Empty;

        // App.fs (包含 NavigationService 實作以滿足 F# 編譯相依性順序)
        var appFs = $"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {project.RootNamespace}

        open System
        open Avalonia
        open Avalonia.Controls
        open Avalonia.Controls.ApplicationLifetimes
        open Avalonia.Controls.Primitives
        open Avalonia.Layout
        open Avalonia.Styling
        open Avalonia.Themes.Fluent
        open Microsoft.Extensions.DependencyInjection
        open Microsoft.Extensions.Logging
        open {project.RootNamespace}.Services

        type App() =
            inherit Application()

            static let mutable _services: IServiceProvider = null
            static let mutable _mainWindow: Window = null
            static let mutable _singleViewLifetime: ISingleViewApplicationLifetime = null

            static member Services with get() = _services and private set(v) = _services <- v
            static member MainWindow with get() = _mainWindow and private set(v) = _mainWindow <- v
            static member val ConfigurePlatformServices: Action<IServiceCollection> = null with get, set

            static member private WrapForMobileViewport(view: Control) : Control =
                if view :? ScrollViewer then
                    view
                else
                    let scrollViewer =
                        ScrollViewer(
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                            HorizontalContentAlignment = HorizontalAlignment.Left,
                            VerticalContentAlignment = VerticalAlignment.Top,
                            Content = view)
                    let mutable attachedInsets: Avalonia.Controls.Platform.IInsetsManager = null
                    let mutable safeAreaHandler: EventHandler<Avalonia.Controls.Platform.SafeAreaChangedArgs> = null
                    scrollViewer.AttachedToVisualTree.Add(fun _ ->
                        let topLevel = TopLevel.GetTopLevel(scrollViewer)
                        if not (isNull topLevel) && not (isNull topLevel.InsetsManager) then
                            let insets = topLevel.InsetsManager
                            attachedInsets <- insets
                            scrollViewer.Padding <- insets.SafeAreaPadding
                            if isNull safeAreaHandler then
                                safeAreaHandler <- EventHandler<Avalonia.Controls.Platform.SafeAreaChangedArgs>(fun _ args -> scrollViewer.Padding <- args.SafeAreaPadding)
                            insets.SafeAreaChanged.RemoveHandler(safeAreaHandler)
                            insets.SafeAreaChanged.AddHandler(safeAreaHandler))
                    scrollViewer.DetachedFromVisualTree.Add(fun _ ->
                        if not (isNull attachedInsets) && not (isNull safeAreaHandler) then
                            attachedInsets.SafeAreaChanged.RemoveHandler(safeAreaHandler))
                    scrollViewer :> Control

            static member SetActiveView(view: Control) =
                if not (isNull _mainWindow) then
                    _mainWindow.Content <- view
                elif not (isNull _singleViewLifetime) then
                    _singleViewLifetime.MainView <- App.WrapForMobileViewport(view)

            static member GetActiveView() : Control =
                if not (isNull _mainWindow) && not (isNull _mainWindow.Content) then
                    match _mainWindow.Content with
                    | :? Control as c -> c
                    | _ -> null
                elif not (isNull _singleViewLifetime) then
                    match _singleViewLifetime.MainView with
                    | :? ScrollViewer as sv when (sv.Content :? Control) -> sv.Content :?> Control
                    | c -> c
                else
                    null

            override this.Initialize() =
                this.Styles.Add(FluentTheme()){dataGridStyleFs}
                this.RequestedThemeVariant <- ThemeVariant.Dark

            override this.OnFrameworkInitializationCompleted() =
                let services = ServiceCollection()
                App.ConfigureServices(services)
                _services <- services.BuildServiceProvider()
                ServiceHost.Services <- _services
                ServiceHost.GetMainWindow <- (fun () -> _mainWindow)

                match this.ApplicationLifetime with
                | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                    let initialView = _services.GetRequiredService<{initialDoc.ViewClassName}>()
                    let window = Window()
                    window.Title <- Config.AppTitle
                    window.Width <- Config.DefaultWindowWidth
                    window.Height <- Config.DefaultWindowHeight
                    window.Content <- initialView
                    _mainWindow <- window
                    desktop.MainWindow <- window
                | :? ISingleViewApplicationLifetime as singleView ->
                    _singleViewLifetime <- singleView
                    singleView.MainView <- App.WrapForMobileViewport(_services.GetRequiredService<{initialDoc.ViewClassName}>())
                | _ -> ()

                base.OnFrameworkInitializationCompleted()

            static member private ConfigureServices(services: IServiceCollection) =
                let logService = InMemoryLogService()
                logService.RedirectStandardOutput()
                services.AddSingleton(logService) |> ignore
                services.AddLogging(fun builder ->
                    builder.SetMinimumLevel(LogLevel.Debug) |> ignore
                    builder.AddProvider(new InMemoryLoggerProvider(logService)) |> ignore) |> ignore
                let viewRegistry = System.Collections.Generic.Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
                {string.Join("\n        ", project.Documents.Select(d => $"viewRegistry[\"{d.ViewClassName}\"] <- typeof<{d.ViewClassName}>"))}
                services.AddSingleton<INavigationService>(fun sp ->
                    NavigationService(sp, viewRegistry, sp.GetService<IWindowNavigationService>()) :> INavigationService) |> ignore
                services.AddSingleton<IDialogService, DialogService>() |> ignore
                if not (isNull App.ConfigurePlatformServices) then
                    App.ConfigurePlatformServices.Invoke(services)
        {fsExtraServices.ToString().TrimEnd()}
        {fsharpLogicRegistrations.ToString().TrimEnd()}
        {fsharpRegistrations.ToString().TrimEnd()}

        and NavigationService(serviceProvider: IServiceProvider, viewRegistry: System.Collections.Generic.IReadOnlyDictionary<string, Type>, windowNavigationService: IWindowNavigationService) =
            let _history = System.Collections.Generic.Stack<Control>()
            let notifyNavigated (view: Control) (parameter: obj) =
                if not (isNull view) then
                    match view.DataContext with
                    | :? INavigationAware as aware -> aware.OnNavigatedTo(parameter)
                    | _ -> ()
            let showWindowCore (viewType: Type) (title: string) (parameter: obj) =
                if isNull (box windowNavigationService) then
                    let current = App.GetActiveView()
                    if not (isNull current) then _history.Push(current)
                    let view = serviceProvider.GetRequiredService(viewType) :?> Control
                    notifyNavigated view parameter
                    App.SetActiveView(view)
                else
                    let view = serviceProvider.GetRequiredService(viewType) :?> Control
                    notifyNavigated view parameter
                    windowNavigationService.ShowWindow(view, title, parameter)
            let showDialogCore (viewType: Type) (title: string) (parameter: obj) =
                if isNull (box windowNavigationService) then
                    let current = App.GetActiveView()
                    if not (isNull current) then _history.Push(current)
                    let view = serviceProvider.GetRequiredService(viewType) :?> Control
                    notifyNavigated view parameter
                    App.SetActiveView(view)
                    System.Threading.Tasks.Task.CompletedTask
                else
                    let view = serviceProvider.GetRequiredService(viewType) :?> Control
                    notifyNavigated view parameter
                    windowNavigationService.ShowDialogAsync(view, title, parameter)

            interface INavigationService with
                member this.CanGoBack = _history.Count > 0

                member this.NavigateTo(viewType: Type, parameter: obj) =
                    ArgumentNullException.ThrowIfNull(viewType)
                    let current = App.GetActiveView()
                    if not (isNull current) then _history.Push(current)
                    let view = serviceProvider.GetRequiredService(viewType) :?> Control
                    notifyNavigated view parameter
                    App.SetActiveView(view)

                member this.NavigateTo(formName: string, parameter: obj) =
                    match viewRegistry.TryGetValue(formName) with
                    | true, vt -> (this :> INavigationService).NavigateTo(vt, parameter)
                    | _ -> ()

                member this.NavigateTo<'TView when 'TView :> Control>(parameter: obj) =
                    (this :> INavigationService).NavigateTo(typeof<'TView>, parameter)

                member this.GoBack() =
                    if _history.Count > 0 then
                        let prev = _history.Pop()
                        App.SetActiveView(prev)

                member this.ShowWindow(formName: string, parameter: obj) =
                    match viewRegistry.TryGetValue(formName) with
                    | true, vt -> showWindowCore vt formName parameter
                    | _ -> ()

                member this.ShowWindow<'TView when 'TView :> Control>(parameter: obj) =
                    showWindowCore typeof<'TView> typeof<'TView>.Name parameter

                member this.ShowDialogAsync(formName: string, parameter: obj) =
                    match viewRegistry.TryGetValue(formName) with
                    | true, vt -> showDialogCore vt formName parameter
                    | _ -> System.Threading.Tasks.Task.CompletedTask

                member this.ShowDialogAsync<'TView when 'TView :> Control>(parameter: obj) =
                    showDialogCore typeof<'TView> typeof<'TView>.Name parameter
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "App.fs"), appFs, SourceFileType.ProjectFile));

        // 3. .Desktop 專案 (.fsproj)
        var desktopFsprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>WinExe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <Nullable>enable</Nullable>
            <NoWarn>$(NoWarn);FS3261;FS3262;FS3263;FS1183;FS0020;3261;3262;3263;1183;0020</NoWarn>
          </PropertyGroup>

          <ItemGroup>
            <ProjectReference Include="../../src/{sharedProjectName}/{sharedProjectName}.fsproj" />
          </ItemGroup>

          <ItemGroup>
            <PackageReference Include="Avalonia.Desktop" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Diagnostics" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
          </ItemGroup>

          <ItemGroup>
            <Compile Include="Program.fs" />
          </ItemGroup>
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, $"{desktopProjectName}.fsproj"), desktopFsprojContent, SourceFileType.ProjectFile));

        // Program.fs
        var programFs = $"""
        // <auto-generated />
        #nowarn "3261" "3262" "3263" "1183" "0020"
        namespace {project.RootNamespace}.Desktop

        open System
        open System.Threading.Tasks
        open Avalonia
        open Avalonia.Controls
        open Avalonia.Fonts.Inter
        open Microsoft.Extensions.DependencyInjection
        open {project.RootNamespace}
        open {project.RootNamespace}.Services

        type DesktopWindowNavigationService() =
            interface IWindowNavigationService with
                member _.ShowWindow(view: Control, title: string, _parameter: obj) =
                    let window = Window(Title = title, Content = view, Width = 800.0, Height = 600.0, WindowStartupLocation = WindowStartupLocation.CenterOwner)
                    if not (isNull App.MainWindow) then window.Show(App.MainWindow) else window.Show()

                member _.ShowDialogAsync(view: Control, title: string, _parameter: obj) : Task =
                    let window = Window(Title = title, Content = view, Width = 800.0, Height = 600.0, WindowStartupLocation = WindowStartupLocation.CenterOwner)
                    if not (isNull App.MainWindow) then
                        window.ShowDialog(App.MainWindow)
                    else
                        let tcs = TaskCompletionSource()
                        window.Closed.Add(fun _ -> tcs.TrySetResult() |> ignore)
                        window.Show()
                        tcs.Task

        module Program =
            [<CompiledName "BuildAvaloniaApp">]
            let buildAvaloniaApp () =
                App.ConfigurePlatformServices <- Action<IServiceCollection>(fun s ->
                    s.AddSingleton<IWindowNavigationService, DesktopWindowNavigationService>() |> ignore)
                AppBuilder.Configure<App>()
                    .UsePlatformDetect()
                    .WithInterFont()
                    .LogToTrace()

            [<EntryPoint; STAThread>]
            let main args =
                buildAvaloniaApp().StartWithClassicDesktopLifetime(args)
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "Program.fs"), programFs, SourceFileType.ProjectFile));

        // 4. 行動端宿主專案：src/{ProjectName}.Android/ (可選)
        if (options.IncludeMobileProject)
        {
            var androidCsprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0-android</TargetFramework>
                <SupportedOSPlatformVersion>21</SupportedOSPlatformVersion>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
                <RootNamespace>{project.RootNamespace}.Android</RootNamespace>
                <ApplicationId>com.afg.{baseProjectName.ToLowerInvariant()}</ApplicationId>
                <ApplicationVersion>1</ApplicationVersion>
                <ApplicationDisplayVersion>1.0</ApplicationDisplayVersion>
                <AndroidPackageFormat>apk</AndroidPackageFormat>
                <RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>
                <PublishTrimmed>false</PublishTrimmed>
                <RunAOTCompilation>false</RunAOTCompilation>
                <AndroidEnablePreBuildValidation>true</AndroidEnablePreBuildValidation>
                <NoWarn>$(NoWarn);NU1903;XA4211</NoWarn>
              </PropertyGroup>

              <ItemGroup>
                <ProjectReference Include="../{sharedProjectName}/{sharedProjectName}.fsproj" />
                <PackageReference Include="Avalonia.Android" Version="{PackageVersions.Avalonia}" />
                <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
              </ItemGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, $"{androidProjectName}.csproj"), androidCsprojContent, SourceFileType.ProjectFile));

            var androidGlobalUsingsCs = $$"""
            // <auto-generated />
            global using System;
            global using Android.App;
            global using Android.Content.PM;
            global using Android.OS;
            global using Avalonia;
            global using Avalonia.Android;
            global using {{project.RootNamespace}};
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "GlobalUsings.cs"), androidGlobalUsingsCs, SourceFileType.ProjectFile));

            var mainActivityCs = $$"""
            // <auto-generated />
            #nullable enable

            namespace {{project.RootNamespace}}.Android;

            [Activity(
                Label = "{{project.Title}}",
                Theme = "@style/MyTheme.NoActionBar",
                Icon = "@drawable/icon",
                MainLauncher = true,
                ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
            public class MainActivity : AvaloniaMainActivity<App>
            {
                protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
                {
                    return base.CustomizeAppBuilder(builder)
                        .WithInterFont();
                }
            }
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "MainActivity.cs"), mainActivityCs, SourceFileType.ProjectFile));

            var stylesXml = """
            <?xml version="1.0" encoding="utf-8" ?>
            <resources>
              <style name="MyTheme.NoActionBar" parent="Theme.AppCompat.DayNight.NoActionBar">
                <item name="android:windowNoTitle">true</item>
                <item name="android:windowActionBar">false</item>
                <item name="android:windowFullscreen">false</item>
                <item name="android:fitsSystemWindows">true</item>
              </style>
            </resources>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "values", "styles.xml"), stylesXml, SourceFileType.ProjectFile));

            var iconXml = """
            <?xml version="1.0" encoding="utf-8"?>
            <vector xmlns:android="http://schemas.android.com/apk/res/android"
                android:width="48dp"
                android:height="48dp"
                android:viewportWidth="48"
                android:viewportHeight="48">
              <path
                  android:fillColor="#3B82F6"
                  android:pathData="M24,4C12.95,4 4,12.95 4,24s8.95,20 20,20 20,-8.95 20,-20S35.05,4 24,4z"/>
            </vector>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "drawable", "icon.xml"), iconXml, SourceFileType.ProjectFile));

            var androidManifestXml = $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <manifest xmlns:android="http://schemas.android.com/apk/res/android"
                      package="com.afg.{{baseProjectName.ToLowerInvariant()}}"
                      android:versionCode="1"
                      android:versionName="1.0">
              <uses-sdk android:minSdkVersion="21" android:targetSdkVersion="34" />
              <application android:label="{{project.Title}}" android:icon="@drawable/icon" android:theme="@style/MyTheme.NoActionBar" />
            </manifest>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "AndroidManifest.xml"), androidManifestXml, SourceFileType.ProjectFile));
        }

        return files;
    }

    /// <summary>
    /// 生成包含 Visual Basic 專案檔 (.vbproj)、.Shared 核心與 .Desktop 桌面宿主之完整 VB.NET 方案檔案集合。
    /// </summary>
    public IReadOnlyList<GeneratedSourceFile> GenerateVisualBasicProject(FormProjectDefinition project, ProjectExportOptions options)
    {
        var files = new List<GeneratedSourceFile>();
        var rawProjectName = string.IsNullOrWhiteSpace(options.CustomProjectName) ? project.ProjectName : options.CustomProjectName;
        var baseProjectName = SanitizeProjectName(rawProjectName);

        var sharedProjectName = $"{baseProjectName}.Shared";
        var desktopProjectName = $"{baseProjectName}.Desktop";
        var androidProjectName = $"{baseProjectName}.Android";

        var sharedDir = Path.Combine("src", sharedProjectName);
        var desktopDir = Path.Combine("src", desktopProjectName);
        var androidDir = Path.Combine("src", androidProjectName);

        // 1. 方案檔 (.slnx)
        var slnxBuilder = new StringBuilder();
        slnxBuilder.AppendLine("<Solution>");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{sharedProjectName}/{sharedProjectName}.vbproj\" />");
        slnxBuilder.AppendLine($"  <Project Path=\"src/{desktopProjectName}/{desktopProjectName}.vbproj\" />");
        if (options.IncludeMobileProject)
        {
            slnxBuilder.AppendLine($"  <Project Path=\"src/{androidProjectName}/{androidProjectName}.csproj\" />");
        }

        var vbprojProjectReferences = new StringBuilder();
        var vbLogicRegistrations = new StringBuilder();
        ProcessLogicServicesVisualBasic(project, baseProjectName, sharedProjectName, sharedDir, slnxBuilder, vbprojProjectReferences, vbLogicRegistrations, files);

        slnxBuilder.AppendLine("</Solution>");
        files.Add(new GeneratedSourceFile($"{baseProjectName}.slnx", slnxBuilder.ToString().TrimEnd(), SourceFileType.SolutionFile));

        // .gitignore
        var gitignoreContent = """
        ## Visual Studio & .NET
        .vs/
        [Bb]in/
        [Oo]bj/
        *.user
        *.suo
        """;
        files.Add(new GeneratedSourceFile(".gitignore", gitignoreContent, SourceFileType.ProjectFile));

        var initialDoc = project.Documents.FirstOrDefault(d => d.ViewClassName == project.InitialFormName) ?? project.Documents[0];
        var hasDataGrid = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.DataGrid);
        var dataGridPkgRef = hasDataGrid
            ? $"\n            <PackageReference Include=\"Avalonia.Controls.DataGrid\" Version=\"{PackageVersions.Avalonia}\" />"
            : string.Empty;
        var vbHasSerialPort = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Any(n => n.Type == ControlType.SerialPortService) ||
            project.Documents.SelectMany(d => d.InjectedServices).Any(s => s.InterfaceName == "ISerialPortService");
        var vbSerialPortPkgRef = vbHasSerialPort
            ? $"\n            <PackageReference Include=\"System.IO.Ports\" Version=\"{PackageVersions.SystemIoPorts}\" />"
            : string.Empty;

        // 2. .Shared 專案 (.vbproj)
        var sharedVbprojProjRefsXml = vbprojProjectReferences.Length > 0
            ? $"\n          <ItemGroup>\n{vbprojProjectReferences.ToString().TrimEnd()}\n          </ItemGroup>"
            : string.Empty;

        var sharedVbprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <OptionExplicit>On</OptionExplicit>
            <OptionStrict>On</OptionStrict>
            <RootNamespace></RootNamespace>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Avalonia" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Themes.Fluent" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />{dataGridPkgRef}{vbSerialPortPkgRef}
            <PackageReference Include="CommunityToolkit.Mvvm" Version="{PackageVersions.CommunityToolkitMvvm}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
            <PackageReference Include="Microsoft.Extensions.Logging" Version="{PackageVersions.MicrosoftExtensionsLogging}" />
          </ItemGroup>

          <ItemGroup>
            <AvaloniaResource Include="Assets/**" />
            <None Update="Assets/**" CopyToOutputDirectory="PreserveNewest" />
          </ItemGroup>{sharedVbprojProjRefsXml}
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, $"{sharedProjectName}.vbproj"), sharedVbprojContent, SourceFileType.ProjectFile));

        // Config.vb
        var configVb = $"""
        ' <auto-generated />
        Namespace {project.RootNamespace}
            Public Module Config
                Public Const AppTitle As String = "{project.Title}"
                Public Const Version As String = "1.0.0"
                Public Const DefaultWindowWidth As Double = {initialDoc.CanvasWidth.ToString(CultureInfo.InvariantCulture)}
                Public Const DefaultWindowHeight As Double = {initialDoc.CanvasHeight.ToString(CultureInfo.InvariantCulture)}
                Public Const CanResize As Boolean = {(initialDoc.CanResize ? "True" : "False")}
                Public Const Topmost As Boolean = {(initialDoc.Topmost ? "True" : "False")}
                Public Const ShowInTaskbar As Boolean = {(initialDoc.ShowInTaskbar ? "True" : "False")}
            End Module
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Config.vb"), configVb, SourceFileType.ProjectFile));

        // Helpers/BitmapHelper.vb
        var bitmapHelperVb = $$"""
        ' <auto-generated />
        Imports System
        Imports System.IO
        Imports System.Net.Http
        Imports Avalonia
        Imports Avalonia.Media
        Imports Avalonia.Media.Imaging
        Imports Avalonia.Platform

        Namespace {{project.RootNamespace}}.Helpers
            Public NotInheritable Class BitmapHelper
                Private Sub New()
                End Sub

                Public Shared Function CreateInitializedBitmap(width As Double, height As Double, Optional backgroundColor As Color? = Nothing) As WriteableBitmap
                    Dim w = CInt(Math.Max(1.0, width))
                    Dim h = CInt(Math.Max(1.0, height))
                    Dim dpi As New Vector(96.0, 96.0)
                    Dim wb As New WriteableBitmap(New PixelSize(w, h), dpi, PixelFormat.Bgra8888, AlphaFormat.Premul)
                    Dim bg = If(backgroundColor.HasValue, backgroundColor.Value, Color.FromArgb(255, 240, 240, 240))
                    Using fb = wb.Lock()
                        Dim totalBytes = fb.RowBytes * h
                        Dim buffer(totalBytes - 1) As Byte
                        Dim cB = bg.B
                        Dim cG = bg.G
                        Dim cR = bg.R
                        Dim cA = bg.A
                        For y = 0 To h - 1
                            Dim rowOffset = y * fb.RowBytes
                            For x = 0 To w - 1
                                Dim offset = rowOffset + (x * 4)
                                buffer(offset + 0) = cB
                                buffer(offset + 1) = cG
                                buffer(offset + 2) = cR
                                buffer(offset + 3) = cA
                            Next
                        Next
                        System.Runtime.InteropServices.Marshal.Copy(buffer, 0, fb.Address, totalBytes)
                    End Using
                    Return wb
                End Function

                Public Shared Function LoadBitmap(pathOrUri As String) As Bitmap
                    If String.IsNullOrWhiteSpace(pathOrUri) Then Return Nothing
                    Dim trimmed = pathOrUri.Trim()
                    If File.Exists(trimmed) Then
                        Try
                            Return New Bitmap(trimmed)
                        Catch
                            Return Nothing
                        End Try
                    ElseIf trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) OrElse trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) Then
                        Try
                            Using client As New HttpClient()
                                client.Timeout = TimeSpan.FromSeconds(10)
                                Dim bytes = client.GetByteArrayAsync(trimmed).GetAwaiter().GetResult()
                                Using ms As New MemoryStream(bytes)
                                    Return New Bitmap(ms)
                                End Using
                            End Using
                        Catch
                            Return Nothing
                        End Try
                    ElseIf trimmed.StartsWith("avares://", StringComparison.OrdinalIgnoreCase) Then
                        Try
                            Dim uri As New Uri(trimmed)
                            If AssetLoader.Exists(uri) Then
                                Using stream = AssetLoader.Open(uri)
                                    Return New Bitmap(stream)
                                End Using
                            Else
                                Dim resPath = uri.AbsolutePath.TrimStart("/"c)
                                Dim baseDir = AppContext.BaseDirectory
                                Dim cand1 = Path.Combine(baseDir, resPath)
                                Dim cand2 = Path.Combine(baseDir, "Assets", Path.GetFileName(resPath))
                                If File.Exists(cand1) Then Return New Bitmap(cand1)
                                If File.Exists(cand2) Then Return New Bitmap(cand2)
                                Return Nothing
                            End If
                        Catch
                            Return Nothing
                        End Try
                    Else
                        Dim baseDir = AppContext.BaseDirectory
                        Dim cand1 = Path.Combine(baseDir, trimmed)
                        Dim cand2 = Path.Combine(baseDir, "Assets", Path.GetFileName(trimmed))
                        If File.Exists(cand1) Then Return New Bitmap(cand1)
                        If File.Exists(cand2) Then Return New Bitmap(cand2)
                        Return Nothing
                    End If
                End Function
            End Class
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Helpers", "BitmapHelper.vb"), bitmapHelperVb, SourceFileType.ProjectFile));

        // Controls/MediaPlayerControl.vb
        var mediaPlayerVb = $$"""
        ' <auto-generated />
        Imports System
        Imports System.IO
        Imports Avalonia
        Imports Avalonia.Controls
        Imports Avalonia.Layout
        Imports Avalonia.Media
        Imports Avalonia.Media.Imaging
        Imports Avalonia.Threading
        Imports {{project.RootNamespace}}.Helpers

        Namespace {{project.RootNamespace}}.Controls
            Public Enum MediaState
                Stopped = 0
                Playing = 1
                Paused = 2
                Buffering = 3
                [Error] = 4
            End Enum

            Public Class MediaPlayerControl
                Inherits UserControl

                Public Shared ReadOnly SourceProperty As StyledProperty(Of String) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, String)("Source")

                Public Shared ReadOnly AutoPlayProperty As StyledProperty(Of Boolean) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, Boolean)("AutoPlay", False)

                Public Shared ReadOnly IsLoopingProperty As StyledProperty(Of Boolean) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, Boolean)("IsLooping", False)

                Public Shared ReadOnly VolumeProperty As StyledProperty(Of Double) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, Double)("Volume", 1.0)

                Public Shared ReadOnly PositionProperty As StyledProperty(Of TimeSpan) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, TimeSpan)("Position", TimeSpan.Zero)

                Public Shared ReadOnly DurationProperty As StyledProperty(Of TimeSpan) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, TimeSpan)("Duration", TimeSpan.FromSeconds(10))

                Public Shared ReadOnly StateProperty As StyledProperty(Of MediaState) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, MediaState)("State", MediaState.Stopped)

                Public Shared ReadOnly CurrentFrameProperty As StyledProperty(Of IImage) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, IImage)("CurrentFrame")

                Public Shared ReadOnly SpeedRatioProperty As StyledProperty(Of Double) =
                    AvaloniaProperty.Register(Of MediaPlayerControl, Double)("SpeedRatio", 1.0)

                Public Event MediaOpened As EventHandler
                Public Event MediaEnded As EventHandler
                Public Event FrameCaptured As EventHandler(Of Bitmap)

                Private ReadOnly _playbackTimer As DispatcherTimer
                Private ReadOnly _frameImage As Image
                Private ReadOnly _titleTextBlock As TextBlock
                Private ReadOnly _btnPlayPause As Button
                Private ReadOnly _btnStop As Button
                Private ReadOnly _seekSlider As Slider
                Private ReadOnly _timeTextBlock As TextBlock

                Public Sub New()
                    Background = New SolidColorBrush(Color.Parse("#09090B"))
                    ClipToBounds = True

                    _frameImage = New Image() With {
                        .HorizontalAlignment = HorizontalAlignment.Stretch,
                        .VerticalAlignment = VerticalAlignment.Stretch
                    }
                    _frameImage.Bind(Image.SourceProperty, Me.GetObservable(CurrentFrameProperty))

                    _titleTextBlock = New TextBlock() With {
                        .Text = "▶ Media Player",
                        .Foreground = New SolidColorBrush(Color.Parse("#F4F4F5")),
                        .FontSize = 13,
                        .FontWeight = FontWeight.SemiBold,
                        .HorizontalAlignment = HorizontalAlignment.Center
                    }

                    _btnPlayPause = New Button() With {.Content = "▶", .FontSize = 11, .Padding = New Thickness(6, 2)}
                    AddHandler _btnPlayPause.Click, Sub()
                                                       If State = MediaState.Playing Then
                                                           Pause()
                                                       Else
                                                           Play()
                                                       End If
                                                   End Sub

                    _btnStop = New Button() With {.Content = "⏹", .FontSize = 11, .Padding = New Thickness(6, 2)}
                    AddHandler _btnStop.Click, Sub() [Stop]()

                    _seekSlider = New Slider() With {.Minimum = 0, .Maximum = 100, .Value = 0, .VerticalAlignment = VerticalAlignment.Center}
                    _timeTextBlock = New TextBlock() With {.Text = "00:00 / 00:10", .FontSize = 10, .Foreground = New SolidColorBrush(Color.Parse("#A1A1AA")), .VerticalAlignment = VerticalAlignment.Center, .Margin = New Thickness(6, 0, 6, 0)}

                    Dim controlsGrid As New Grid()
                    controlsGrid.ColumnDefinitions.Add(New ColumnDefinition(GridLength.Auto))
                    controlsGrid.ColumnDefinitions.Add(New ColumnDefinition(GridLength.Auto))
                    controlsGrid.ColumnDefinitions.Add(New ColumnDefinition(GridLength.Star))
                    controlsGrid.ColumnDefinitions.Add(New ColumnDefinition(GridLength.Auto))

                    Grid.SetColumn(_btnPlayPause, 0)
                    Grid.SetColumn(_btnStop, 1)
                    Grid.SetColumn(_seekSlider, 2)
                    Grid.SetColumn(_timeTextBlock, 3)

                    controlsGrid.Children.Add(_btnPlayPause)
                    controlsGrid.Children.Add(_btnStop)
                    controlsGrid.Children.Add(_seekSlider)
                    controlsGrid.Children.Add(_timeTextBlock)

                    Dim controlsBar As New Border() With {
                        .VerticalAlignment = VerticalAlignment.Bottom,
                        .Background = New SolidColorBrush(Color.Parse("#D918181B")),
                        .BorderBrush = New SolidColorBrush(Color.Parse("#27272A")),
                        .BorderThickness = New Thickness(0, 1, 0, 0),
                        .Padding = New Thickness(8, 4),
                        .Child = controlsGrid
                    }

                    Dim hudPanel As New StackPanel() With {.HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
                    hudPanel.Children.Add(_titleTextBlock)

                    Dim mainGrid As New Grid()
                    mainGrid.Children.Add(_frameImage)
                    mainGrid.Children.Add(hudPanel)
                    mainGrid.Children.Add(controlsBar)
                    Content = mainGrid

                    _playbackTimer = New DispatcherTimer() With {.Interval = TimeSpan.FromMilliseconds(50)}
                    AddHandler _playbackTimer.Tick, AddressOf OnPlaybackTick
                End Sub

                Public Property Source As String
                    Get
                        Return GetValue(SourceProperty)
                    End Get
                    Set(value As String)
                        SetValue(SourceProperty, value)
                        If Not String.IsNullOrWhiteSpace(value) Then Load(value)
                    End Set
                End Property

                Public Property AutoPlay As Boolean
                    Get
                        Return GetValue(AutoPlayProperty)
                    End Get
                    Set(value As Boolean)
                        SetValue(AutoPlayProperty, value)
                    End Set
                End Property

                Public Property IsLooping As Boolean
                    Get
                        Return GetValue(IsLoopingProperty)
                    End Get
                    Set(value As Boolean)
                        SetValue(IsLoopingProperty, value)
                    End Set
                End Property

                Public Property Volume As Double
                    Get
                        Return GetValue(VolumeProperty)
                    End Get
                    Set(value As Double)
                        SetValue(VolumeProperty, Math.Clamp(value, 0.0, 1.0))
                    End Set
                End Property

                Public Property Position As TimeSpan
                    Get
                        Return GetValue(PositionProperty)
                    End Get
                    Set(value As TimeSpan)
                        SetValue(PositionProperty, value)
                    End Set
                End Property

                Public Property Duration As TimeSpan
                    Get
                        Return GetValue(DurationProperty)
                    End Get
                    Set(value As TimeSpan)
                        SetValue(DurationProperty, value)
                    End Set
                End Property

                Public Property State As MediaState
                    Get
                        Return GetValue(StateProperty)
                    End Get
                    Set(value As MediaState)
                        SetValue(StateProperty, value)
                    End Set
                End Property

                Public Property CurrentFrame As IImage
                    Get
                        Return GetValue(CurrentFrameProperty)
                    End Get
                    Set(value As IImage)
                        SetValue(CurrentFrameProperty, value)
                    End Set
                End Property

                Public Property SpeedRatio As Double
                    Get
                        Return GetValue(SpeedRatioProperty)
                    End Get
                    Set(value As Double)
                        SetValue(SpeedRatioProperty, Math.Clamp(value, 0.25, 4.0))
                    End Set
                End Property

                Private Function FormatTime(ts As TimeSpan) As String
                    Return $"{CInt(ts.TotalMinutes):D2}:{ts.Seconds:D2}"
                End Function

                Private Sub UpdatePlaybackUi()
                    _timeTextBlock.Text = $"{FormatTime(Position)} / {FormatTime(Duration)}"
                    If Duration > TimeSpan.Zero Then
                        _seekSlider.Value = (Position.TotalSeconds / Duration.TotalSeconds) * 100.0
                    End If
                    If State = MediaState.Playing Then
                        _btnPlayPause.Content = "⏸"
                    Else
                        _btnPlayPause.Content = "▶"
                    End If
                End Sub

                Private Sub OnPlaybackTick(sender As Object, e As EventArgs)
                    If State <> MediaState.Playing Then Return
                    Dim newPos = Position + TimeSpan.FromMilliseconds(50)
                    If Duration > TimeSpan.Zero AndAlso newPos >= Duration Then
                        If IsLooping Then
                            Position = TimeSpan.Zero
                        Else
                            Position = Duration
                            [Stop]()
                        End If
                    Else
                        Position = newPos
                    End If
                    UpdatePlaybackUi()
                End Sub

                Public Sub Play()
                    If Duration <= TimeSpan.Zero Then Duration = TimeSpan.FromSeconds(30)
                    State = MediaState.Playing
                    _playbackTimer.Start()
                    UpdatePlaybackUi()
                End Sub

                Public Sub Pause()
                    If State = MediaState.Playing Then
                        State = MediaState.Paused
                        _playbackTimer.Stop()
                        UpdatePlaybackUi()
                    End If
                End Sub

                Public Sub [Stop]()
                    State = MediaState.Stopped
                    _playbackTimer.Stop()
                    Position = TimeSpan.Zero
                    UpdatePlaybackUi()
                End Sub

                Public Sub Seek(pos As TimeSpan)
                    Dim clamped = If(pos < TimeSpan.Zero, TimeSpan.Zero, If(Duration > TimeSpan.Zero AndAlso pos > Duration, Duration, pos))
                    Position = clamped
                    UpdatePlaybackUi()
                End Sub

                Public Sub Seek(seconds As Double)
                    Seek(TimeSpan.FromSeconds(seconds))
                End Sub

                Public Sub SetVolume(vol As Double)
                    Volume = vol
                End Sub

                Public Sub SetSpeedRatio(speed As Double)
                    SpeedRatio = speed
                End Sub

                Public Sub Load(sourcePath As String)
                    If String.IsNullOrWhiteSpace(sourcePath) Then
                        [Stop]()
                        CurrentFrame = Nothing
                        _titleTextBlock.Text = "▶ Media Player"
                    Else
                        Dim bmp = BitmapHelper.LoadBitmap(sourcePath)
                        If bmp IsNot Nothing Then CurrentFrame = bmp
                        Dim name = Path.GetFileName(sourcePath)
                        _titleTextBlock.Text = If(String.IsNullOrWhiteSpace(name), sourcePath, name)
                        RaiseEvent MediaOpened(Me, EventArgs.Empty)
                        If AutoPlay Then Play()
                    End If
                End Sub

                Public Function LoadAsync(sourcePath As String) As System.Threading.Tasks.Task
                    Load(sourcePath)
                    Return System.Threading.Tasks.Task.CompletedTask
                End Function

                Public Function CaptureFrame() As Bitmap
                    Dim captured As Bitmap = Nothing
                    Dim bmp = TryCast(CurrentFrame, Bitmap)
                    If bmp IsNot Nothing Then
                        Using ms As New MemoryStream()
                            bmp.Save(ms)
                            ms.Position = 0
                            captured = New Bitmap(ms)
                        End Using
                    ElseIf Bounds.Width > 0 AndAlso Bounds.Height > 0 Then
                        Dim rtb As New RenderTargetBitmap(New PixelSize(CInt(Math.Max(1.0, Bounds.Width)), CInt(Math.Max(1.0, Bounds.Height))))
                        rtb.Render(Me)
                        captured = rtb
                    End If
                    RaiseEvent FrameCaptured(Me, captured)
                    Return captured
                End Function

                Public Function CaptureFrameAsync() As System.Threading.Tasks.Task(Of Bitmap)
                    Return System.Threading.Tasks.Task.FromResult(CaptureFrame())
                End Function
            End Class
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Controls", "MediaPlayerControl.vb"), mediaPlayerVb, SourceFileType.ProjectFile));

        // Services/PlatformServices.vb (日誌、對話方塊與硬體通訊服務)
        var platformServicesVb = $$"""
        ' <auto-generated />
        Option Explicit On
        Option Strict On

        Imports System
        Imports System.Collections.ObjectModel
        Imports System.IO
        Imports System.Text
        Imports System.Threading.Tasks
        Imports Avalonia.Threading
        Imports Microsoft.Extensions.DependencyInjection
        Imports Microsoft.Extensions.Logging

        Namespace {{project.RootNamespace}}.Services
            Public Class LogEntry
                Public ReadOnly Property Timestamp As DateTime
                Public ReadOnly Property Level As LogLevel
                Public ReadOnly Property Category As String
                Public ReadOnly Property Message As String
                Public ReadOnly Property Exception As Exception

                Public Sub New(ts As DateTime, lvl As LogLevel, cat As String, msg As String, Optional ex As Exception = Nothing)
                    Timestamp = ts
                    Level = lvl
                    Category = cat
                    Message = msg
                    Exception = ex
                End Sub

                Public Overrides Function ToString() As String
                    Return $"[{Timestamp:HH:mm:ss}] [{Level}] [{Category}] {Message}"
                End Function
            End Class

            Public NotInheritable Class ConsoleRedirectWriter
                Inherits TextWriter

                Private ReadOnly _logService As InMemoryLogService
                Private ReadOnly _category As String
                Private ReadOnly _level As LogLevel
                Private ReadOnly _original As TextWriter

                Public Sub New(logService As InMemoryLogService, category As String, level As LogLevel, original As TextWriter)
                    _logService = logService
                    _category = category
                    _level = level
                    _original = original
                End Sub

                Public Overrides ReadOnly Property Encoding As Encoding
                    Get
                        Return Encoding.UTF8
                    End Get
                End Property

                Public Overrides Sub WriteLine(value As String)
                    If _original IsNot Nothing Then _original.WriteLine(value)
                    If Not String.IsNullOrWhiteSpace(value) Then
                        _logService.AddLog(_level, _category, value)
                    End If
                End Sub
            End Class

            Public NotInheritable Class InMemoryLogService
                Public ReadOnly Property Logs As New ObservableCollection(Of LogEntry)()

                Public Sub AddLog(level As LogLevel, category As String, message As String, Optional ex As Exception = Nothing)
                    Dim entry As New LogEntry(DateTime.Now, level, category, message, ex)
                    If Dispatcher.UIThread.CheckAccess() Then
                        If Logs.Count > 1000 Then Logs.RemoveAt(0)
                        Logs.Add(entry)
                    Else
                        Dispatcher.UIThread.Post(Sub()
                                                     If Logs.Count > 1000 Then Logs.RemoveAt(0)
                                                     Logs.Add(entry)
                                                 End Sub)
                    End If
                End Sub

                Public Sub Clear()
                    If Dispatcher.UIThread.CheckAccess() Then
                        Logs.Clear()
                    Else
                        Dispatcher.UIThread.Post(Sub() Logs.Clear())
                    End If
                End Sub

                Public Sub RedirectStandardOutput()
                    Dim outWriter As New ConsoleRedirectWriter(Me, "Console.Out", LogLevel.Information, Console.Out)
                    Dim errWriter As New ConsoleRedirectWriter(Me, "Console.Error", LogLevel.Error, Console.Error)
                    Console.SetOut(outWriter)
                    Console.SetError(errWriter)
                End Sub
            End Class

            Public NotInheritable Class InMemoryLogger
                Implements ILogger

                Private ReadOnly _category As String
                Private ReadOnly _logService As InMemoryLogService

                Public Sub New(category As String, logService As InMemoryLogService)
                    _category = category
                    _logService = logService
                End Sub

                Public Function BeginScope(Of TState)(state As TState) As IDisposable Implements ILogger.BeginScope
                    Return Nothing
                End Function

                Public Function IsEnabled(logLevel As LogLevel) As Boolean Implements ILogger.IsEnabled
                    Return True
                End Function

                Public Sub Log(Of TState)(logLevel As LogLevel, eventId As EventId, state As TState, ex As Exception, formatter As Func(Of TState, Exception, String)) Implements ILogger.Log
                    If formatter IsNot Nothing Then
                        Dim msg = formatter(state, ex)
                        If Not String.IsNullOrWhiteSpace(msg) Then
                            _logService.AddLog(logLevel, _category, msg, ex)
                        End If
                    End If
                End Sub
            End Class

            Public NotInheritable Class InMemoryLoggerProvider
                Implements ILoggerProvider

                Private ReadOnly _logService As InMemoryLogService

                Public Sub New(logService As InMemoryLogService)
                    _logService = logService
                End Sub

                Public Function CreateLogger(categoryName As String) As ILogger Implements ILoggerProvider.CreateLogger
                    Return New InMemoryLogger(categoryName, _logService)
                End Function

                Public Sub Dispose() Implements IDisposable.Dispose
                End Sub
            End Class

            Public Interface IDialogService
                Function ShowOpenFileDialog(Optional title As String = "開啟檔案", Optional filter As String = Nothing) As String
                Function ShowOpenFileDialogAsync(Optional title As String = "開啟檔案", Optional filter As String = Nothing) As Task(Of String)
                Function ShowSaveFileDialog(Optional title As String = "儲存檔案", Optional defaultFileName As String = "Untitled", Optional defaultExtension As String = Nothing, Optional filter As String = Nothing) As String
                Function ShowSaveFileDialogAsync(Optional title As String = "儲存檔案", Optional defaultFileName As String = "Untitled", Optional defaultExtension As String = Nothing, Optional filter As String = Nothing) As Task(Of String)
                Function ShowMessageBox(message As String, Optional title As String = "提示") As Boolean
                Function ShowMessageBoxAsync(message As String, Optional title As String = "提示") As Task(Of Boolean)
            End Interface

            Public Class DialogService
                Implements IDialogService

                Public Function ShowOpenFileDialog(Optional title As String = "開啟檔案", Optional filter As String = Nothing) As String Implements IDialogService.ShowOpenFileDialog
                    Return Nothing
                End Function

                Public Function ShowOpenFileDialogAsync(Optional title As String = "開啟檔案", Optional filter As String = Nothing) As Task(Of String) Implements IDialogService.ShowOpenFileDialogAsync
                    Return Task.FromResult(Of String)(Nothing)
                End Function

                Public Function ShowSaveFileDialog(Optional title As String = "儲存檔案", Optional defaultFileName As String = "Untitled", Optional defaultExtension As String = Nothing, Optional filter As String = Nothing) As String Implements IDialogService.ShowSaveFileDialog
                    Return Nothing
                End Function

                Public Function ShowSaveFileDialogAsync(Optional title As String = "儲存檔案", Optional defaultFileName As String = "Untitled", Optional defaultExtension As String = Nothing, Optional filter As String = Nothing) As Task(Of String) Implements IDialogService.ShowSaveFileDialogAsync
                    Return Task.FromResult(Of String)(Nothing)
                End Function

                Public Function ShowMessageBox(message As String, Optional title As String = "提示") As Boolean Implements IDialogService.ShowMessageBox
                    Return True
                End Function

                Public Function ShowMessageBoxAsync(message As String, Optional title As String = "提示") As Task(Of Boolean) Implements IDialogService.ShowMessageBoxAsync
                    Return Task.FromResult(True)
                End Function
            End Class

            Public Class OpenFileDialog
                Public Property Title As String = "開啟檔案"
                Public Property Filter As String
                Public Property AllowMultiple As Boolean
                Public Event FileOk As EventHandler(Of String)

                Public Function Show() As String
                    Dim svc = If(App.Services IsNot Nothing, App.Services.GetService(Of IDialogService)(), New DialogService())
                    Dim res = If(svc IsNot Nothing, svc.ShowOpenFileDialog(Title, Filter), Nothing)
                    If Not String.IsNullOrEmpty(res) Then RaiseEvent FileOk(Me, res)
                    Return res
                End Function

                Public Function ShowAsync() As Task(Of String)
                    Return Task.FromResult(Show())
                End Function
            End Class

            Public Class SaveFileDialog
                Public Property Title As String = "儲存檔案"
                Public Property DefaultExtension As String
                Public Property Filter As String
                Public Event FileOk As EventHandler(Of String)

                Public Function Show(Optional defaultFileName As String = Nothing) As String
                    Dim svc = If(App.Services IsNot Nothing, App.Services.GetService(Of IDialogService)(), New DialogService())
                    Dim res = If(svc IsNot Nothing, svc.ShowSaveFileDialog(Title, If(defaultFileName, "Untitled"), DefaultExtension, Filter), Nothing)
                    If Not String.IsNullOrEmpty(res) Then RaiseEvent FileOk(Me, res)
                    Return res
                End Function

                Public Function ShowAsync(Optional defaultFileName As String = Nothing) As Task(Of String)
                    Return Task.FromResult(Show(defaultFileName))
                End Function
            End Class

            Public Class MessageBox
                Public Property Title As String = "提示"
                Public Property Message As String = String.Empty
                Public Event Confirmed As EventHandler(Of Boolean?)

                Public Function Show() As Boolean?
                    Dim svc = If(App.Services IsNot Nothing, App.Services.GetService(Of IDialogService)(), New DialogService())
                    Dim res As Boolean? = If(svc IsNot Nothing, svc.ShowMessageBox(Message, Title), True)
                    RaiseEvent Confirmed(Me, res)
                    Return res
                End Function

                Public Function ShowAsync(Optional msg As String = Nothing, Optional ttl As String = Nothing) As Task(Of Boolean?)
                    If msg IsNot Nothing Then Message = msg
                    If ttl IsNot Nothing Then Title = ttl
                    Return Task.FromResult(Show())
                End Function
            End Class

        {{HardwareServicesSource.GenerateVisualBasicHardwareServices(vbHasSerialPort)}}
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "PlatformServices.vb"), platformServicesVb, SourceFileType.ProjectFile));

        // INavigationService.vb
        var inavVb = $"""
        ' <auto-generated />
        Imports System
        Imports System.Threading.Tasks
        Imports Avalonia.Controls

        Namespace {project.RootNamespace}.Services
            Public Interface INavigationAware
                Sub OnNavigatedTo(parameter As Object)
            End Interface

            Public Interface IWindowNavigationService
                Sub ShowWindow(view As Control, title As String, Optional parameter As Object = Nothing)
                Function ShowDialogAsync(view As Control, title As String, Optional parameter As Object = Nothing) As Task
            End Interface

            Public Interface INavigationService
                ReadOnly Property CanGoBack As Boolean
                Sub NavigateTo(Of TView As Control)(Optional parameter As Object = Nothing)
                Sub NavigateTo(viewType As Type, Optional parameter As Object = Nothing)
                Sub NavigateTo(formName As String, Optional parameter As Object = Nothing)
                Sub GoBack()
                Sub ShowWindow(Of TView As Control)(Optional parameter As Object = Nothing)
                Sub ShowWindow(formName As String, Optional parameter As Object = Nothing)
                Function ShowDialogAsync(Of TView As Control)(Optional parameter As Object = Nothing) As Task
                Function ShowDialogAsync(formName As String, Optional parameter As Object = Nothing) As Task
            End Interface
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "INavigationService.vb"), inavVb, SourceFileType.ProjectFile));

        // NavigationService.vb
        var navVb = $"""
        ' <auto-generated />
        Imports System
        Imports System.Collections.Generic
        Imports System.Threading.Tasks
        Imports Avalonia.Controls
        Imports Microsoft.Extensions.DependencyInjection
        Imports {project.RootNamespace}

        Namespace {project.RootNamespace}.Services
            Public Class NavigationService
                Implements INavigationService

                Private ReadOnly _serviceProvider As IServiceProvider
                Private ReadOnly _viewRegistry As IReadOnlyDictionary(Of String, Type)
                Private ReadOnly _windowNavigationService As IWindowNavigationService
                Private ReadOnly _history As New Stack(Of Control)()

                Public Sub New(serviceProvider As IServiceProvider, Optional viewRegistry As IReadOnlyDictionary(Of String, Type) = Nothing, Optional windowNavigationService As IWindowNavigationService = Nothing)
                    _serviceProvider = serviceProvider
                    _viewRegistry = viewRegistry
                    _windowNavigationService = windowNavigationService
                End Sub

                Public ReadOnly Property CanGoBack As Boolean Implements INavigationService.CanGoBack
                    Get
                        Return _history.Count > 0
                    End Get
                End Property

                Public Sub NavigateTo(Of TView As Control)(Optional parameter As Object = Nothing) Implements INavigationService.NavigateTo
                    NavigateTo(GetType(TView), parameter)
                End Sub

                Public Sub NavigateTo(viewType As Type, Optional parameter As Object = Nothing) Implements INavigationService.NavigateTo
                    ArgumentNullException.ThrowIfNull(viewType)
                    Dim current = App.GetActiveView()
                    If current IsNot Nothing Then _history.Push(current)
                    Dim view = DirectCast(_serviceProvider.GetRequiredService(viewType), Control)
                    NotifyNavigated(view, parameter)
                    App.SetActiveView(view)
                End Sub

                Public Sub NavigateTo(formName As String, Optional parameter As Object = Nothing) Implements INavigationService.NavigateTo
                    Dim viewType As Type = Nothing
                    If _viewRegistry IsNot Nothing AndAlso _viewRegistry.TryGetValue(formName, viewType) Then
                        NavigateTo(viewType, parameter)
                    End If
                End Sub

                Public Sub GoBack() Implements INavigationService.GoBack
                    If _history.Count > 0 Then
                        App.SetActiveView(_history.Pop())
                    End If
                End Sub

                Public Sub ShowWindow(Of TView As Control)(Optional parameter As Object = Nothing) Implements INavigationService.ShowWindow
                    ShowWindowCore(GetType(TView), GetType(TView).Name, parameter)
                End Sub

                Public Sub ShowWindow(formName As String, Optional parameter As Object = Nothing) Implements INavigationService.ShowWindow
                    Dim viewType As Type = Nothing
                    If _viewRegistry IsNot Nothing AndAlso _viewRegistry.TryGetValue(formName, viewType) Then
                        ShowWindowCore(viewType, formName, parameter)
                    End If
                End Sub

                Public Function ShowDialogAsync(Of TView As Control)(Optional parameter As Object = Nothing) As Task Implements INavigationService.ShowDialogAsync
                    Return ShowDialogCoreAsync(GetType(TView), GetType(TView).Name, parameter)
                End Function

                Public Function ShowDialogAsync(formName As String, Optional parameter As Object = Nothing) As Task Implements INavigationService.ShowDialogAsync
                    Dim viewType As Type = Nothing
                    If _viewRegistry IsNot Nothing AndAlso _viewRegistry.TryGetValue(formName, viewType) Then
                        Return ShowDialogCoreAsync(viewType, formName, parameter)
                    End If
                    Return Task.CompletedTask
                End Function

                Private Sub ShowWindowCore(viewType As Type, title As String, parameter As Object)
                    If _windowNavigationService Is Nothing Then
                        NavigateTo(viewType, parameter)
                        Return
                    End If
                    Dim view = DirectCast(_serviceProvider.GetRequiredService(viewType), Control)
                    NotifyNavigated(view, parameter)
                    _windowNavigationService.ShowWindow(view, title, parameter)
                End Sub

                Private Function ShowDialogCoreAsync(viewType As Type, title As String, parameter As Object) As Task
                    If _windowNavigationService Is Nothing Then
                        NavigateTo(viewType, parameter)
                        Return Task.CompletedTask
                    End If
                    Dim view = DirectCast(_serviceProvider.GetRequiredService(viewType), Control)
                    NotifyNavigated(view, parameter)
                    Return _windowNavigationService.ShowDialogAsync(view, title, parameter)
                End Function

                Private Shared Sub NotifyNavigated(view As Control, parameter As Object)
                    Dim aware = TryCast(view.DataContext, INavigationAware)
                    If aware IsNot Nothing Then aware.OnNavigatedTo(parameter)
                End Sub
            End Class
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", "NavigationService.vb"), navVb, SourceFileType.ProjectFile));

        // 彙整硬體服務 (VB)
        var vbHardwareNodes = project.Documents
            .SelectMany(d => AstTreeOperations.Flatten(d.RootNode))
            .Where(n => n.Type is ControlType.BluetoothClient or ControlType.SerialPortService)
            .ToList();
        var vbExtraServices = new StringBuilder();
        if (vbHardwareNodes.Any(n => n.Type == ControlType.BluetoothClient))
            vbExtraServices.AppendLine("            services.AddSingleton(Of IBluetoothClient, BluetoothClient)()");
        if (vbHardwareNodes.Any(n => n.Type == ControlType.SerialPortService))
            vbExtraServices.AppendLine("            services.AddSingleton(Of ISerialPortService, SerialPortService)()");

        // ViewModels and Views
        var vbRegistrations = new StringBuilder();
        foreach (var doc in project.Documents)
        {
            var effectiveDoc = doc with { RootNamespace = project.RootNamespace };
            var viewRes = _vbViewGenerator.Generate(effectiveDoc);
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Views", viewRes.FileName), viewRes.Content, SourceFileType.View));

            if (effectiveDoc.ArchitectureMode != ArchitectureMode.CodeBehind)
            {
                var vmRes = _vbViewModelGenerator.Generate(effectiveDoc);
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "ViewModels", vmRes.FileName), vmRes.Content, SourceFileType.ViewModel));

                vbRegistrations.AppendLine($"            services.AddTransient(Of {effectiveDoc.ViewModelClassName})()");
                vbRegistrations.AppendLine($"            services.AddTransient(Of {effectiveDoc.ViewClassName})(Function(sp) New {effectiveDoc.ViewClassName}() With {{ .DataContext = sp.GetRequiredService(Of {effectiveDoc.ViewModelClassName})() }})");
            }
            else
            {
                vbRegistrations.AppendLine($"            services.AddTransient(Of {effectiveDoc.ViewClassName})()");
            }
        }

        var dataGridStyleVb = hasDataGrid
            ? "\n                    Me.Styles.Add(New Avalonia.Markup.Xaml.Styling.StyleInclude(New Uri(\"avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml\")) With { .Source = New Uri(\"avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml\") })"
            : string.Empty;

        // App.vb
        var appVb = $"""
        ' <auto-generated />
        Imports System
        Imports Avalonia
        Imports Avalonia.Controls
        Imports Avalonia.Controls.ApplicationLifetimes
        Imports Avalonia.Controls.Primitives
        Imports Avalonia.Layout
        Imports Avalonia.Styling
        Imports Avalonia.Themes.Fluent
        Imports Microsoft.Extensions.DependencyInjection
        Imports Microsoft.Extensions.Logging
        Imports {project.RootNamespace}.Services

        Namespace {project.RootNamespace}
            Public Class App
                Inherits Application

                Private Shared _services As IServiceProvider
                Private Shared _mainWindow As Window
                Private Shared _singleViewLifetime As ISingleViewApplicationLifetime

                Public Shared Property Services As IServiceProvider
                    Get
                        Return _services
                    End Get
                    Private Set(value As IServiceProvider)
                        _services = value
                    End Set
                End Property

                Public Shared Property MainWindow As Window
                    Get
                        Return _mainWindow
                    End Get
                    Private Set(value As Window)
                        _mainWindow = value
                    End Set
                End Property

                Public Shared Property ConfigurePlatformServices As Action(Of IServiceCollection)

                Public Shared Function GetActiveView() As Control
                    If _mainWindow IsNot Nothing AndAlso TypeOf _mainWindow.Content Is Control Then
                        Return DirectCast(_mainWindow.Content, Control)
                    End If
                    If _singleViewLifetime IsNot Nothing Then
                        Dim sv = TryCast(_singleViewLifetime.MainView, ScrollViewer)
                        If sv IsNot Nothing AndAlso TypeOf sv.Content Is Control Then
                            Return DirectCast(sv.Content, Control)
                        End If
                        Return _singleViewLifetime.MainView
                    End If
                    Return Nothing
                End Function

                Private Shared Function WrapForMobileViewport(view As Control) As Control
                    If TypeOf view Is ScrollViewer Then Return view
                    Dim scrollViewer As New ScrollViewer()
                    scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
                    scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                    scrollViewer.HorizontalContentAlignment = HorizontalAlignment.Left
                    scrollViewer.VerticalContentAlignment = VerticalAlignment.Top
                    scrollViewer.Content = view
                    Dim attachedInsets As Avalonia.Controls.Platform.IInsetsManager = Nothing
                    Dim safeAreaHandler As EventHandler(Of Avalonia.Controls.Platform.SafeAreaChangedArgs) =
                        Sub(s, args) scrollViewer.Padding = args.SafeAreaPadding

                    AddHandler scrollViewer.AttachedToVisualTree,
                        Sub(s, e)
                            Dim tl = TopLevel.GetTopLevel(scrollViewer)
                            If tl IsNot Nothing AndAlso tl.InsetsManager IsNot Nothing Then
                                attachedInsets = tl.InsetsManager
                                scrollViewer.Padding = attachedInsets.SafeAreaPadding
                                RemoveHandler attachedInsets.SafeAreaChanged, safeAreaHandler
                                AddHandler attachedInsets.SafeAreaChanged, safeAreaHandler
                            End If
                        End Sub

                    AddHandler scrollViewer.DetachedFromVisualTree,
                        Sub(s, e)
                            If attachedInsets IsNot Nothing Then
                                RemoveHandler attachedInsets.SafeAreaChanged, safeAreaHandler
                            End If
                        End Sub

                    Return scrollViewer
                End Function

                Public Shared Sub SetActiveView(view As Control)
                    If _mainWindow IsNot Nothing Then
                        _mainWindow.Content = view
                    ElseIf _singleViewLifetime IsNot Nothing Then
                        _singleViewLifetime.MainView = WrapForMobileViewport(view)
                    End If
                End Sub

                Public Overrides Sub Initialize()
                    Me.Styles.Add(New FluentTheme()){dataGridStyleVb}
                    Me.RequestedThemeVariant = ThemeVariant.Dark
                End Sub

                Public Overrides Sub OnFrameworkInitializationCompleted()
                    Dim services As New ServiceCollection()
                    ConfigureServices(services)
                    _services = services.BuildServiceProvider()

                    If TypeOf ApplicationLifetime Is IClassicDesktopStyleApplicationLifetime Then
                        Dim desktop = DirectCast(ApplicationLifetime, IClassicDesktopStyleApplicationLifetime)
                        Dim initialView = _services.GetRequiredService(Of {initialDoc.ViewClassName})()
                        Dim window As New Window()
                        window.Title = Config.AppTitle
                        window.Width = Config.DefaultWindowWidth
                        window.Height = Config.DefaultWindowHeight
                        window.Content = initialView
                        _mainWindow = window
                        desktop.MainWindow = window
                    ElseIf TypeOf ApplicationLifetime Is ISingleViewApplicationLifetime Then
                        Dim singleView = DirectCast(ApplicationLifetime, ISingleViewApplicationLifetime)
                        _singleViewLifetime = singleView
                        singleView.MainView = WrapForMobileViewport(_services.GetRequiredService(Of {initialDoc.ViewClassName})())
                    End If

                    MyBase.OnFrameworkInitializationCompleted()
                End Sub

                Private Shared Sub ConfigureServices(services As IServiceCollection)
                    Dim logService As New InMemoryLogService()
                    logService.RedirectStandardOutput()
                    services.AddSingleton(logService)
                    services.AddLogging(Sub(builder)
                                            builder.SetMinimumLevel(LogLevel.Debug)
                                            builder.AddProvider(New InMemoryLoggerProvider(logService))
                                        End Sub)
                    Dim viewRegistry As New System.Collections.Generic.Dictionary(Of String, Type)(StringComparer.OrdinalIgnoreCase)
                    {string.Join("\n            ", project.Documents.Select(d => $"viewRegistry(\"{d.ViewClassName}\") = GetType({d.ViewClassName})"))}
                    services.AddSingleton(Of INavigationService)(Function(sp) New NavigationService(sp, viewRegistry, sp.GetService(Of IWindowNavigationService)()))
                    services.AddSingleton(Of IDialogService, DialogService)()
                    If ConfigurePlatformServices IsNot Nothing Then ConfigurePlatformServices.Invoke(services)
        {vbExtraServices.ToString().TrimEnd()}
        {vbLogicRegistrations.ToString().TrimEnd()}
        {vbRegistrations.ToString().TrimEnd()}
                End Sub
            End Class
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "App.vb"), appVb, SourceFileType.ProjectFile));

        // 3. .Desktop 專案 (.vbproj)
        var desktopVbprojContent = $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>WinExe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <RootNamespace></RootNamespace>
            <StartupObject>Sub Main</StartupObject>
          </PropertyGroup>

          <ItemGroup>
            <ProjectReference Include="../../src/{sharedProjectName}/{sharedProjectName}.vbproj" />
          </ItemGroup>

          <ItemGroup>
            <PackageReference Include="Avalonia.Desktop" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Avalonia.Diagnostics" Version="{PackageVersions.Avalonia}" />
            <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="{PackageVersions.MicrosoftExtensionsDependencyInjection}" />
          </ItemGroup>
        </Project>
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, $"{desktopProjectName}.vbproj"), desktopVbprojContent, SourceFileType.ProjectFile));

        // DesktopWindowNavigationService.vb
        var desktopWinNavVb = $$"""
        ' <auto-generated />
        Imports System.Threading.Tasks
        Imports Avalonia.Controls
        Imports {{project.RootNamespace}}
        Imports {{project.RootNamespace}}.Services

        Namespace {{project.RootNamespace}}.Desktop
            Public Class DesktopWindowNavigationService
                Implements IWindowNavigationService

                Public Sub ShowWindow(view As Control, title As String, Optional parameter As Object = Nothing) Implements IWindowNavigationService.ShowWindow
                    Dim window As New Window() With { .Title = title, .Content = view, .Width = 800, .Height = 600, .WindowStartupLocation = WindowStartupLocation.CenterOwner }
                    If App.MainWindow IsNot Nothing Then
                        window.Show(App.MainWindow)
                    Else
                        window.Show()
                    End If
                End Sub

                Public Function ShowDialogAsync(view As Control, title As String, Optional parameter As Object = Nothing) As Task Implements IWindowNavigationService.ShowDialogAsync
                    Dim window As New Window() With { .Title = title, .Content = view, .Width = 800, .Height = 600, .WindowStartupLocation = WindowStartupLocation.CenterOwner }
                    If App.MainWindow IsNot Nothing Then
                        Return window.ShowDialog(App.MainWindow)
                    End If
                    Dim tcs As New TaskCompletionSource()
                    AddHandler window.Closed, Sub(s, e) tcs.TrySetResult()
                    window.Show()
                    Return tcs.Task
                End Function
            End Class
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "DesktopWindowNavigationService.vb"), desktopWinNavVb, SourceFileType.ProjectFile));

        // Program.vb
        var programVb = $"""
        ' <auto-generated />
        Imports System
        Imports Avalonia
        Imports Avalonia.Fonts.Inter
        Imports Microsoft.Extensions.DependencyInjection
        Imports {project.RootNamespace}
        Imports {project.RootNamespace}.Services

        Namespace {project.RootNamespace}.Desktop
            Public Module Program
                Public Function BuildAvaloniaApp() As AppBuilder
                    App.ConfigurePlatformServices = Sub(services) services.AddSingleton(Of IWindowNavigationService, DesktopWindowNavigationService)()
                    Return AppBuilder.Configure(Of App)() _
                        .UsePlatformDetect() _
                        .WithInterFont() _
                        .LogToTrace()
                End Function

                <STAThread>
                Public Sub Main(args As String())
                    BuildAvaloniaApp().StartWithClassicDesktopLifetime(args)
                End Sub
            End Module
        End Namespace
        """;
        files.Add(new GeneratedSourceFile(Path.Combine(desktopDir, "Program.vb"), programVb, SourceFileType.ProjectFile));

        // 4. 行動端宿主專案：src/{ProjectName}.Android/ (可選)
        if (options.IncludeMobileProject)
        {
            var androidCsprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0-android</TargetFramework>
                <SupportedOSPlatformVersion>21</SupportedOSPlatformVersion>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
                <RootNamespace>{project.RootNamespace}.Android</RootNamespace>
                <ApplicationId>com.afg.{baseProjectName.ToLowerInvariant()}</ApplicationId>
                <ApplicationVersion>1</ApplicationVersion>
                <ApplicationDisplayVersion>1.0</ApplicationDisplayVersion>
                <AndroidPackageFormat>apk</AndroidPackageFormat>
                <RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>
                <PublishTrimmed>false</PublishTrimmed>
                <RunAOTCompilation>false</RunAOTCompilation>
                <AndroidEnablePreBuildValidation>true</AndroidEnablePreBuildValidation>
                <NoWarn>$(NoWarn);NU1903;XA4211</NoWarn>
              </PropertyGroup>

              <ItemGroup>
                <ProjectReference Include="../{sharedProjectName}/{sharedProjectName}.vbproj" />
                <PackageReference Include="Avalonia.Android" Version="{PackageVersions.Avalonia}" />
                <PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />
              </ItemGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, $"{androidProjectName}.csproj"), androidCsprojContent, SourceFileType.ProjectFile));

            var androidGlobalUsingsCs = $$"""
            // <auto-generated />
            global using System;
            global using Android.App;
            global using Android.Content.PM;
            global using Android.OS;
            global using Avalonia;
            global using Avalonia.Android;
            global using {{project.RootNamespace}};
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "GlobalUsings.cs"), androidGlobalUsingsCs, SourceFileType.ProjectFile));

            var mainActivityCs = $$"""
            // <auto-generated />
            #nullable enable

            namespace {{project.RootNamespace}}.Android;

            [Activity(
                Label = "{{project.Title}}",
                Theme = "@style/MyTheme.NoActionBar",
                Icon = "@drawable/icon",
                MainLauncher = true,
                ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
            public class MainActivity : AvaloniaMainActivity<App>
            {
                protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
                {
                    return base.CustomizeAppBuilder(builder)
                        .WithInterFont();
                }
            }
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "MainActivity.cs"), mainActivityCs, SourceFileType.ProjectFile));

            var stylesXml = """
            <?xml version="1.0" encoding="utf-8" ?>
            <resources>
              <style name="MyTheme.NoActionBar" parent="Theme.AppCompat.DayNight.NoActionBar">
                <item name="android:windowNoTitle">true</item>
                <item name="android:windowActionBar">false</item>
                <item name="android:windowFullscreen">false</item>
                <item name="android:fitsSystemWindows">true</item>
              </style>
            </resources>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "values", "styles.xml"), stylesXml, SourceFileType.ProjectFile));

            var iconXml = """
            <?xml version="1.0" encoding="utf-8"?>
            <vector xmlns:android="http://schemas.android.com/apk/res/android"
                android:width="48dp"
                android:height="48dp"
                android:viewportWidth="48"
                android:viewportHeight="48">
              <path
                  android:fillColor="#3B82F6"
                  android:pathData="M24,4C12.95,4 4,12.95 4,24s8.95,20 20,20 20,-8.95 20,-20S35.05,4 24,4z"/>
            </vector>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "Resources", "drawable", "icon.xml"), iconXml, SourceFileType.ProjectFile));

            var androidManifestXml = $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <manifest xmlns:android="http://schemas.android.com/apk/res/android"
                      package="com.afg.{{baseProjectName.ToLowerInvariant()}}"
                      android:versionCode="1"
                      android:versionName="1.0">
              <uses-sdk android:minSdkVersion="21" android:targetSdkVersion="34" />
              <application android:label="{{project.Title}}" android:icon="@drawable/icon" android:theme="@style/MyTheme.NoActionBar" />
            </manifest>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(androidDir, "AndroidManifest.xml"), androidManifestXml, SourceFileType.ProjectFile));
        }

        return files;
    }

    private static void ProcessLogicServicesCSharp(
        FormProjectDefinition project,
        string baseProjectName,
        string sharedProjectName,
        string sharedDir,
        StringBuilder slnxBuilder,
        StringBuilder projectReferencesBuilder,
        StringBuilder diRegistrationsBuilder,
        List<GeneratedSourceFile> files)
    {
        var allLogicServices = project.LogicServices
            .Concat(project.Documents.SelectMany(LogicServiceAggregator.AggregateFromDocument))
            .DistinctBy(s => s.ServiceName)
            .ToList();

        if (allLogicServices.Count == 0) return;

        var csServices = allLogicServices.Where(s => s.Language == TargetLanguage.CSharp).ToList();
        var fsServices = allLogicServices.Where(s => s.Language == TargetLanguage.FSharp).ToList();
        var vbServices = allLogicServices.Where(s => s.Language == TargetLanguage.VisualBasic).ToList();
        var cppServices = allLogicServices.Where(s => s.Language == TargetLanguage.Cpp).ToList();

        // 1. C# 邏輯服務（同語言）：輸出至 src/{sharedProjectName}/Services/
        foreach (var s in csServices)
        {
            var (iface, impl) = CSharpLogicGenerator.Generate(s);
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", iface.FileName), iface.Content, SourceFileType.Service));
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", impl.FileName), impl.Content, SourceFileType.Service));
            diRegistrationsBuilder.AppendLine($"        services.AddSingleton<global::{s.Namespace}.{s.InterfaceName}, global::{s.Namespace}.{s.ServiceName}>();");
        }

        // 2. F# 跨語言獨立專案：src/{baseProjectName}.Logic.FSharp/
        if (fsServices.Count > 0)
        {
            var fsProjName = $"{baseProjectName}.Logic.FSharp";
            var fsDir = Path.Combine("src", fsProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{fsProjName}/{fsProjName}.fsproj\" />");
            projectReferencesBuilder.AppendLine($"    <ProjectReference Include=\"../{fsProjName}/{fsProjName}.fsproj\" />");

            var fsCompileItems = new StringBuilder();
            foreach (var s in fsServices)
            {
                var fsFile = FSharpLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(fsDir, fsFile.FileName), fsFile.Content, SourceFileType.Service));
                fsCompileItems.AppendLine($"    <Compile Include=\"{fsFile.FileName}\" />");
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<global::{s.Namespace}.{s.InterfaceName}, global::{s.Namespace}.{s.ServiceName}>();");
            }

            var fsprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <NoWarn>$(NoWarn);FS3261;FS3262;FS3263;FS1183;FS0020;3261;3262;3263;1183;0020</NoWarn>
              </PropertyGroup>

              <ItemGroup>
            {fsCompileItems.ToString().TrimEnd()}
              </ItemGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(fsDir, $"{fsProjName}.fsproj"), fsprojContent, SourceFileType.ProjectFile));
        }

        // 3. VB 跨語言獨立專案：src/{baseProjectName}.Logic.VB/
        if (vbServices.Count > 0)
        {
            var vbProjName = $"{baseProjectName}.Logic.VB";
            var vbDir = Path.Combine("src", vbProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{vbProjName}/{vbProjName}.vbproj\" />");
            projectReferencesBuilder.AppendLine($"    <ProjectReference Include=\"../{vbProjName}/{vbProjName}.vbproj\" />");

            foreach (var s in vbServices)
            {
                var (iface, impl) = VisualBasicLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(vbDir, iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(vbDir, impl.FileName), impl.Content, SourceFileType.Service));
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<global::{s.Namespace}.{s.InterfaceName}, global::{s.Namespace}.{s.ServiceName}>();");
            }

            var vbprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <RootNamespace></RootNamespace>
              </PropertyGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(vbDir, $"{vbProjName}.vbproj"), vbprojContent, SourceFileType.ProjectFile));
        }

        // 4. C++ 原生專案：src/{baseProjectName}.Logic.Cpp/ 與 C# Interop Bridge
        if (cppServices.Count > 0)
        {
            var cppProjName = $"{baseProjectName}.Logic.Cpp";
            var cppDir = Path.Combine("src", cppProjName);
            var cppFilesList = new List<string>();

            foreach (var s in cppServices)
            {
                var (h, cpp, _) = CppLogicGenerator.GenerateNative(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, h.FileName), h.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cpp.FileName), cpp.Content, SourceFileType.Service));
                cppFilesList.Add(cpp.FileName);

                var (iface, _) = CSharpLogicGenerator.Generate(s);
                var bridge = CppLogicGenerator.GenerateCSharpBridge(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", bridge.FileName), bridge.Content, SourceFileType.Service));

                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<global::{s.Namespace}.{s.InterfaceName}, global::{s.Namespace}.{s.ServiceName}NativeBridge>();");
            }

            var cmake = CppLogicGenerator.GenerateNativeCMake(cppProjName, cppFilesList);
            files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cmake.FileName), cmake.Content, SourceFileType.ProjectFile));
        }
    }

    private static void ProcessLogicServicesFSharp(
        FormProjectDefinition project,
        string baseProjectName,
        string sharedProjectName,
        string sharedDir,
        StringBuilder slnxBuilder,
        StringBuilder fsprojCompileItems,
        StringBuilder fsprojProjectReferences,
        StringBuilder diRegistrationsBuilder,
        List<GeneratedSourceFile> files)
    {
        var allLogicServices = project.LogicServices
            .Concat(project.Documents.SelectMany(LogicServiceAggregator.AggregateFromDocument))
            .DistinctBy(s => s.ServiceName)
            .ToList();

        if (allLogicServices.Count == 0) return;

        var fsServices = allLogicServices.Where(s => s.Language == TargetLanguage.FSharp).ToList();
        var csServices = allLogicServices.Where(s => s.Language == TargetLanguage.CSharp).ToList();
        var vbServices = allLogicServices.Where(s => s.Language == TargetLanguage.VisualBasic).ToList();
        var cppServices = allLogicServices.Where(s => s.Language == TargetLanguage.Cpp).ToList();

        // 1. F# 邏輯服務（同語言）：輸出至 src/{sharedProjectName}/Services/
        foreach (var s in fsServices)
        {
            var fsFile = FSharpLogicGenerator.Generate(s);
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", fsFile.FileName), fsFile.Content, SourceFileType.Service));
            fsprojCompileItems.AppendLine($"    <Compile Include=\"Services/{fsFile.FileName}\" />");
            diRegistrationsBuilder.AppendLine($"        services.AddSingleton<{s.Namespace}.{s.InterfaceName}, {s.Namespace}.{s.ServiceName}>() |> ignore");
        }

        // 2. C# 跨語言獨立專案：src/{baseProjectName}.Logic.CSharp/
        if (csServices.Count > 0)
        {
            var csProjName = $"{baseProjectName}.Logic.CSharp";
            var csDir = Path.Combine("src", csProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{csProjName}/{csProjName}.csproj\" />");
            fsprojProjectReferences.AppendLine($"    <ProjectReference Include=\"../{csProjName}/{csProjName}.csproj\" />");

            foreach (var s in csServices)
            {
                var (iface, impl) = CSharpLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(csDir, iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(csDir, impl.FileName), impl.Content, SourceFileType.Service));
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<{s.Namespace}.{s.InterfaceName}, {s.Namespace}.{s.ServiceName}>() |> ignore");
            }

            var csprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
              </PropertyGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(csDir, $"{csProjName}.csproj"), csprojContent, SourceFileType.ProjectFile));
        }

        // 3. VB 跨語言獨立專案：src/{baseProjectName}.Logic.VB/
        if (vbServices.Count > 0)
        {
            var vbProjName = $"{baseProjectName}.Logic.VB";
            var vbDir = Path.Combine("src", vbProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{vbProjName}/{vbProjName}.vbproj\" />");
            fsprojProjectReferences.AppendLine($"    <ProjectReference Include=\"../{vbProjName}/{vbProjName}.vbproj\" />");

            foreach (var s in vbServices)
            {
                var (iface, impl) = VisualBasicLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(vbDir, iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(vbDir, impl.FileName), impl.Content, SourceFileType.Service));
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<{s.Namespace}.{s.InterfaceName}, {s.Namespace}.{s.ServiceName}>() |> ignore");
            }

            var vbprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <RootNamespace></RootNamespace>
              </PropertyGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(vbDir, $"{vbProjName}.vbproj"), vbprojContent, SourceFileType.ProjectFile));
        }

        // 4. C++ 原生專案：src/{baseProjectName}.Logic.Cpp/ 與 F# Interop Bridge
        if (cppServices.Count > 0)
        {
            var cppProjName = $"{baseProjectName}.Logic.Cpp";
            var cppDir = Path.Combine("src", cppProjName);
            var cppFilesList = new List<string>();

            foreach (var s in cppServices)
            {
                var (h, cpp, _) = CppLogicGenerator.GenerateNative(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, h.FileName), h.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cpp.FileName), cpp.Content, SourceFileType.Service));
                cppFilesList.Add(cpp.FileName);

                var fsIface = FSharpLogicGenerator.Generate(s, interfaceOnly: true);
                var bridge = CppLogicGenerator.GenerateFSharpBridge(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", fsIface.FileName), fsIface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", bridge.FileName), bridge.Content, SourceFileType.Service));
                fsprojCompileItems.AppendLine($"    <Compile Include=\"Services/{fsIface.FileName}\" />");
                fsprojCompileItems.AppendLine($"    <Compile Include=\"Services/{bridge.FileName}\" />");

                diRegistrationsBuilder.AppendLine($"        services.AddSingleton<{s.Namespace}.{s.InterfaceName}, {s.Namespace}.{s.ServiceName}NativeBridge>() |> ignore");
            }

            var cmake = CppLogicGenerator.GenerateNativeCMake(cppProjName, cppFilesList);
            files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cmake.FileName), cmake.Content, SourceFileType.ProjectFile));
        }
    }

    private static void ProcessLogicServicesVisualBasic(
        FormProjectDefinition project,
        string baseProjectName,
        string sharedProjectName,
        string sharedDir,
        StringBuilder slnxBuilder,
        StringBuilder vbprojProjectReferences,
        StringBuilder diRegistrationsBuilder,
        List<GeneratedSourceFile> files)
    {
        var allLogicServices = project.LogicServices
            .Concat(project.Documents.SelectMany(LogicServiceAggregator.AggregateFromDocument))
            .DistinctBy(s => s.ServiceName)
            .ToList();

        if (allLogicServices.Count == 0) return;

        var vbServices = allLogicServices.Where(s => s.Language == TargetLanguage.VisualBasic).ToList();
        var csServices = allLogicServices.Where(s => s.Language == TargetLanguage.CSharp).ToList();
        var fsServices = allLogicServices.Where(s => s.Language == TargetLanguage.FSharp).ToList();
        var cppServices = allLogicServices.Where(s => s.Language == TargetLanguage.Cpp).ToList();

        // 1. VB 邏輯服務（同語言）：輸出至 src/{sharedProjectName}/Services/
        foreach (var s in vbServices)
        {
            var (iface, impl) = VisualBasicLogicGenerator.Generate(s);
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", iface.FileName), iface.Content, SourceFileType.Service));
            files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", impl.FileName), impl.Content, SourceFileType.Service));
            diRegistrationsBuilder.AppendLine($"        services.AddSingleton(Of Global.{s.Namespace}.{s.InterfaceName}, Global.{s.Namespace}.{s.ServiceName})()");
        }

        // 2. C# 跨語言獨立專案：src/{baseProjectName}.Logic.CSharp/
        if (csServices.Count > 0)
        {
            var csProjName = $"{baseProjectName}.Logic.CSharp";
            var csDir = Path.Combine("src", csProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{csProjName}/{csProjName}.csproj\" />");
            vbprojProjectReferences.AppendLine($"    <ProjectReference Include=\"../{csProjName}/{csProjName}.csproj\" />");

            foreach (var s in csServices)
            {
                var (iface, impl) = CSharpLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(csDir, iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(csDir, impl.FileName), impl.Content, SourceFileType.Service));
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton(Of Global.{s.Namespace}.{s.InterfaceName}, Global.{s.Namespace}.{s.ServiceName})()");
            }

            var csprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
              </PropertyGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(csDir, $"{csProjName}.csproj"), csprojContent, SourceFileType.ProjectFile));
        }

        // 3. F# 跨語言獨立專案：src/{baseProjectName}.Logic.FSharp/
        if (fsServices.Count > 0)
        {
            var fsProjName = $"{baseProjectName}.Logic.FSharp";
            var fsDir = Path.Combine("src", fsProjName);
            slnxBuilder.AppendLine($"  <Project Path=\"src/{fsProjName}/{fsProjName}.fsproj\" />");
            vbprojProjectReferences.AppendLine($"    <ProjectReference Include=\"../{fsProjName}/{fsProjName}.fsproj\" />");

            var fsCompileItems = new StringBuilder();
            foreach (var s in fsServices)
            {
                var fsFile = FSharpLogicGenerator.Generate(s);
                files.Add(new GeneratedSourceFile(Path.Combine(fsDir, fsFile.FileName), fsFile.Content, SourceFileType.Service));
                fsCompileItems.AppendLine($"    <Compile Include=\"{fsFile.FileName}\" />");
                diRegistrationsBuilder.AppendLine($"        services.AddSingleton(Of Global.{s.Namespace}.{s.InterfaceName}, Global.{s.Namespace}.{s.ServiceName})()");
            }

            var fsprojContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <NoWarn>$(NoWarn);FS3261;FS3262;FS3263;FS1183;FS0020;3261;3262;3263;1183;0020</NoWarn>
              </PropertyGroup>

              <ItemGroup>
            {fsCompileItems.ToString().TrimEnd()}
              </ItemGroup>
            </Project>
            """;
            files.Add(new GeneratedSourceFile(Path.Combine(fsDir, $"{fsProjName}.fsproj"), fsprojContent, SourceFileType.ProjectFile));
        }

        // 4. C++ 原生專案：src/{baseProjectName}.Logic.Cpp/ 與 VB Interop Bridge
        if (cppServices.Count > 0)
        {
            var cppProjName = $"{baseProjectName}.Logic.Cpp";
            var cppDir = Path.Combine("src", cppProjName);
            var cppFilesList = new List<string>();

            foreach (var s in cppServices)
            {
                var (h, cpp, _) = CppLogicGenerator.GenerateNative(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, h.FileName), h.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cpp.FileName), cpp.Content, SourceFileType.Service));
                cppFilesList.Add(cpp.FileName);

                var (iface, _) = VisualBasicLogicGenerator.Generate(s);
                var bridge = CppLogicGenerator.GenerateVisualBasicBridge(s, cppProjName);
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", iface.FileName), iface.Content, SourceFileType.Service));
                files.Add(new GeneratedSourceFile(Path.Combine(sharedDir, "Services", bridge.FileName), bridge.Content, SourceFileType.Service));

                diRegistrationsBuilder.AppendLine($"        services.AddSingleton(Of Global.{s.Namespace}.{s.InterfaceName}, Global.{s.Namespace}.{s.ServiceName}NativeBridge)()");
            }

            var cmake = CppLogicGenerator.GenerateNativeCMake(cppProjName, cppFilesList);
            files.Add(new GeneratedSourceFile(Path.Combine(cppDir, cmake.FileName), cmake.Content, SourceFileType.ProjectFile));
        }
    }

    /// <summary>
    /// 對專案名稱進行消毒，移除目錄穿越符號、非法字元與路徑分隔符號。
    /// </summary>
    public static string SanitizeProjectName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return "AvaloniaApp";
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (var ch in rawName.Trim())
        {
            if (Array.IndexOf(invalidChars, ch) < 0 && ch is not '/' and not '\\' and not ':' and not '<' and not '>' and not '"' and not '|' and not '?' and not '*')
            {
                sb.Append(ch);
            }
        }

        var result = sb.ToString().Replace("..", string.Empty, StringComparison.Ordinal).Trim('.', ' ');
        return string.IsNullOrWhiteSpace(result) ? "AvaloniaApp" : result;
    }
}
