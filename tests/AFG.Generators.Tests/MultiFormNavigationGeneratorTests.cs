using System.Diagnostics;
using AFG.Generators.CSharpMarkup;
using AFG.Generators.FSharp;
using AFG.Generators.Mvvm;
using AFG.Generators.ProjectExport;
using AFG.Generators.VisualBasic;

namespace AFG.Generators.Tests;

public sealed class MultiFormNavigationGeneratorTests
{
    private static FormDocument BuildNavDocument(
        TargetLanguage lang,
        ArchitectureMode arch,
        bool preInjectNavService = false,
        bool includeNonVisualNav = false,
        bool isAsync = false,
        bool withParams = true)
    {
        var param = withParams ? "SelectedItem" : null;
        var children = new List<AstNode>
        {
            new()
            {
                Id = "btn_nav",
                Name = "NavBtn",
                Type = ControlType.Button,
                Content = "Go",
                Events =
                [
                    new EventMappingDefinition(
                        "Click",
                        "OpenDetailCommand",
                        IsAsync: isAsync,
                        Navigation: new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", param))
                ]
            },
            new()
            {
                Id = "btn_back",
                Name = "BackBtn",
                Type = ControlType.Button,
                Content = "Back",
                Events =
                [
                    new EventMappingDefinition(
                        "Click",
                        "GoBackCommand",
                        IsAsync: isAsync,
                        Navigation: new NavigationActionDefinition(NavigationMode.GoBack))
                ]
            },
            new()
            {
                Id = "btn_win",
                Name = "WinBtn",
                Type = ControlType.Button,
                Content = "Window",
                Events =
                [
                    new EventMappingDefinition(
                        "Click",
                        "OpenWinCommand",
                        IsAsync: isAsync,
                        Navigation: new NavigationActionDefinition(NavigationMode.ShowWindow, "DetailView", param))
                ]
            },
            new()
            {
                Id = "btn_dlg",
                Name = "DlgBtn",
                Type = ControlType.Button,
                Content = "Dialog",
                Events =
                [
                    new EventMappingDefinition(
                        "Click",
                        "OpenDlgCommand",
                        IsAsync: isAsync,
                        Navigation: new NavigationActionDefinition(NavigationMode.ShowDialog, "DetailView", param))
                ]
            }
        };

        if (includeNonVisualNav)
        {
            children.Add(new AstNode
            {
                Id = "timer1",
                Name = "AutoTimer",
                Type = ControlType.DispatcherTimer,
                Interval = 500,
                Events =
                [
                    new EventMappingDefinition(
                        "Tick",
                        "TimerNavCommand",
                        IsAsync: isAsync,
                        Navigation: new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", null))
                ]
            });
        }

        var bindings = withParams
            ? new List<BindingDefinition> { new("Text", "SelectedItem", CustomDataType: "string") }
            : [];

        if (withParams)
        {
            children.Add(new AstNode
            {
                Id = "txt_param",
                Name = "ParamBox",
                Type = ControlType.TextBox,
                Bindings = [.. bindings]
            });
        }

        return new FormDocument
        {
            ProjectName = $"NavDemo{lang}",
            RootNamespace = $"NavDemo{lang}",
            ViewClassName = "MainFormView",
            ViewModelClassName = "MainFormViewModel",
            TargetLanguage = lang,
            ArchitectureMode = arch,
            InjectedServices = preInjectNavService
                ? [new ServiceDependencyDefinition("INavigationService", "NavigationService")]
                : [],
            Events =
            [
                new EventMappingDefinition(
                    "Loaded",
                    "FormLoadedNavCommand",
                    IsAsync: isAsync,
                    Navigation: new NavigationActionDefinition(NavigationMode.Navigate, "DetailView"))
            ],
            RootNode = new AstNode
            {
                Id = "root",
                Type = ControlType.Canvas,
                Children = [.. children]
            }
        };
    }

    private static FormProjectDefinition BuildTwoFormProject(TargetLanguage lang, ArchitectureMode arch)
    {
        var mainDoc = BuildNavDocument(lang, arch, isAsync: true, withParams: true);
        var detailDoc = new FormDocument
        {
            ProjectName = mainDoc.ProjectName,
            RootNamespace = mainDoc.RootNamespace,
            ViewClassName = "DetailView",
            ViewModelClassName = "DetailViewModel",
            TargetLanguage = lang,
            ArchitectureMode = arch,
            RootNode = new AstNode
            {
                Id = "detail_root",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "detail_back",
                        Name = "ReturnBtn",
                        Type = ControlType.Button,
                        Content = "Return",
                        Events =
                        [
                            new EventMappingDefinition(
                                "Click",
                                "ReturnCommand",
                                IsAsync: false,
                                Navigation: new NavigationActionDefinition(NavigationMode.GoBack))
                        ]
                    }
                ]
            }
        };

        return new FormProjectDefinition
        {
            ProjectName = mainDoc.ProjectName ?? "NavDemoApp",
            RootNamespace = mainDoc.RootNamespace,
            Title = $"Nav Demo {lang}",
            InitialFormName = "MainFormView",
            TargetLanguage = lang,
            Documents = [mainDoc, detailDoc]
        };
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    public void MvvmViewModelGenerator_ShouldInjectNavigationServiceAndEmitAllModes(
        bool preInject, bool isAsync, bool withParams)
    {
        var doc = BuildNavDocument(TargetLanguage.CSharp, ArchitectureMode.PureMvvm, preInject, includeNonVisualNav: true, isAsync, withParams);
        var file = new MvvmViewModelGenerator().Generate(doc);

        file.Content.Should().Contain("INavigationService");
        file.Content.Should().Contain("NavigateTo<DetailView>");
        file.Content.Should().Contain("GoBack()");
        file.Content.Should().Contain("ShowWindow<DetailView>");
        file.Content.Should().Contain("ShowDialogAsync<DetailView>");

        if (preInject)
        {
            // Deduplicated: should only declare field once
            file.Content.Split("private readonly INavigationService").Length.Should().Be(2);
        }

        if (isAsync)
        {
            file.Content.Should().Contain("await Task.CompletedTask;");
            file.Content.Should().Contain("await _navigationService.ShowDialogAsync<DetailView>");
        }
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    public void FSharpViewModelGenerator_ShouldInjectNavigationServiceAndUseStringFormNames(
        bool preInject, bool includeNonVisual, bool isAsync, bool withParams)
    {
        var doc = BuildNavDocument(TargetLanguage.FSharp, ArchitectureMode.PureMvvm, preInject, includeNonVisual, isAsync, withParams);
        var file = new FSharpViewModelGenerator().Generate(doc);

        file.Content.Should().Contain("INavigationService");
        file.Content.Should().Contain("NavigateTo(\"DetailView\"");
        file.Content.Should().Contain("GoBack()");
        file.Content.Should().Contain("ShowWindow(\"DetailView\"");
        file.Content.Should().Contain("ShowDialogAsync(\"DetailView\"");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    public void VisualBasicViewModelGenerator_ShouldInjectNavigationServiceAndEmitAllModes(
        bool preInject, bool isAsync, bool withParams)
    {
        var doc = BuildNavDocument(TargetLanguage.VisualBasic, ArchitectureMode.PureMvvm, preInject, includeNonVisualNav: true, isAsync, withParams);
        var file = new VisualBasicViewModelGenerator().Generate(doc);

        file.Content.Should().Contain("INavigationService");
        file.Content.Should().Contain("NavigateTo(Of DetailView)");
        file.Content.Should().Contain("GoBack()");
        file.Content.Should().Contain("ShowWindow(Of DetailView)");
        file.Content.Should().Contain("ShowDialogAsync(Of DetailView)");
    }

    [Fact]
    public void CodeBehindViewGenerators_ShouldEmitNavigationCallsAcrossAllThreeLanguages()
    {
        var csDoc = BuildNavDocument(TargetLanguage.CSharp, ArchitectureMode.CodeBehind, includeNonVisualNav: true, isAsync: true);
        var csView = new CSharpMarkupViewGenerator().Generate(csDoc);
        csView.Content.Should().Contain("INavigationService");
        csView.Content.Should().Contain("NavigateTo<DetailView>");
        csView.Content.Should().Contain("GoBack()");
        csView.Content.Should().Contain("ShowWindow<DetailView>");
        csView.Content.Should().Contain("ShowDialogAsync<DetailView>");

        var fsDoc = BuildNavDocument(TargetLanguage.FSharp, ArchitectureMode.CodeBehind, includeNonVisualNav: true, isAsync: true);
        var fsView = new FSharpViewGenerator().Generate(fsDoc);
        fsView.Content.Should().Contain("INavigationService");
        fsView.Content.Should().Contain("NavigateTo(\"DetailView\"");
        fsView.Content.Should().Contain("GoBack()");
        fsView.Content.Should().Contain("ShowWindow(\"DetailView\"");
        fsView.Content.Should().Contain("ShowDialogAsync(\"DetailView\"");

        var vbDoc = BuildNavDocument(TargetLanguage.VisualBasic, ArchitectureMode.CodeBehind, includeNonVisualNav: true, isAsync: true);
        var vbView = new VisualBasicViewGenerator().Generate(vbDoc);
        vbView.Content.Should().Contain("INavigationService");
        vbView.Content.Should().Contain("NavigateTo(Of DetailView)");
        vbView.Content.Should().Contain("GoBack()");
        vbView.Content.Should().Contain("ShowWindow(Of DetailView)");
        vbView.Content.Should().Contain("ShowDialogAsync(Of DetailView)");
    }

    [Theory]
    [InlineData(TargetLanguage.CSharp, ArchitectureMode.PureMvvm)]
    [InlineData(TargetLanguage.CSharp, ArchitectureMode.CodeBehind)]
    [InlineData(TargetLanguage.FSharp, ArchitectureMode.PureMvvm)]
    [InlineData(TargetLanguage.FSharp, ArchitectureMode.CodeBehind)]
    [InlineData(TargetLanguage.VisualBasic, ArchitectureMode.PureMvvm)]
    [InlineData(TargetLanguage.VisualBasic, ArchitectureMode.CodeBehind)]
    public async Task ExportMultiFormToFolderAsync_ShouldGenerateAndCompileWithDotnetBuild(
        TargetLanguage lang, ArchitectureMode arch)
    {
        var project = BuildTwoFormProject(lang, arch);
        var exportService = new ProjectExportService();
        var tempDir = Path.Combine(TestTempPathHelper.GetTempPath(), $"AFG_MultiForm_{lang}_{arch}_{Guid.NewGuid():N}");

        try
        {
            await exportService.ExportMultiFormToFolderAsync(
                project,
                tempDir,
                new ProjectExportOptions(IncludeMobileProject: false));

            var allContents = Directory.GetFiles(tempDir, "*.*", SearchOption.AllDirectories)
                .Select(File.ReadAllText)
                .ToList();

            allContents.Should().Contain(c => c.Contains("INavigationAware"));
            allContents.Should().Contain(c => c.Contains("IWindowNavigationService"));
            allContents.Should().Contain(c => c.Contains("DesktopWindowNavigationService"));

            var ext = lang switch
            {
                TargetLanguage.FSharp => ".fsproj",
                TargetLanguage.VisualBasic => ".vbproj",
                _ => ".csproj"
            };
            var desktopProj = Directory.GetFiles(tempDir, $"*.Desktop{ext}", SearchOption.AllDirectories).Single();

            var psi = new ProcessStartInfo("dotnet", $"build \"{desktopProj}\" -c Release")
            {
                WorkingDirectory = tempDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            using var proc = Process.Start(psi)!;
            var stdout = await proc.StandardOutput.ReadToEndAsync();
            var stderr = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();

            proc.ExitCode.Should().Be(0, $"Exported {lang}/{arch} project failed to build:\n{stdout}\n{stderr}");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
