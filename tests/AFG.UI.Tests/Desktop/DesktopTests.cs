using System.Reflection;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Serialization;
using AFG.Desktop;
using AFG.Desktop.Services;
using AFG.Desktop.Views;
using AFG.Shared.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using FluentAssertions;

namespace AFG.UI.Tests.Desktop;

public class DesktopTests
{
    public class FakeStorageProxy : DispatchProxy
    {
        public IReadOnlyList<IStorageFile> FilesToReturn { get; set; } = [];
        public IStorageFile? SaveFileToReturn { get; set; }
        public IReadOnlyList<IStorageFolder> FoldersToReturn { get; set; } = [];
        public bool YieldBeforeResult { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "OpenFilePickerAsync" => YieldBeforeResult ? YieldFiles() : Task.FromResult(FilesToReturn),
            "SaveFilePickerAsync" => Task.FromResult(SaveFileToReturn),
            "OpenFolderPickerAsync" => Task.FromResult(FoldersToReturn),
            _ => null
        };

        private async Task<IReadOnlyList<IStorageFile>> YieldFiles()
        {
            await Task.Yield();
            return FilesToReturn;
        }
    }

    public class FakeStorageItemProxy : DispatchProxy
    {
        public Uri ItemUri { get; set; } = new("file:///C:/temp/mock.afg.json");

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Path" => ItemUri,
            "get_Name" => Path.GetFileName(ItemUri.LocalPath),
            _ => null
        };
    }

    private static IStorageFile CreateFakeFile(string path)
    {
        var file = DispatchProxy.Create<IStorageFile, FakeStorageItemProxy>();
        ((FakeStorageItemProxy)(object)file).ItemUri = new Uri(path);
        return file;
    }

    private static IStorageFolder CreateFakeFolder(string path)
    {
        var folder = DispatchProxy.Create<IStorageFolder, FakeStorageItemProxy>();
        ((FakeStorageItemProxy)(object)folder).ItemUri = new Uri(path);
        return folder;
    }

    public class FakeLifetimeProxy : DispatchProxy
    {
        public string[]? ArgsValue { get; set; }
        public Window? MainWindowValue { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Args" => ArgsValue,
            "get_MainWindow" => MainWindowValue,
            "set_MainWindow" => MainWindowValue = args?[0] as Window,
            _ => null
        };
    }

    [AvaloniaFact]
    public void Program_BuildAvaloniaApp_And_ConfigureDesktopLifetime_ShouldWork()
    {
        var builder = Program.BuildAvaloniaApp();
        builder.Should().NotBeNull();
        var prevMain = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        try
        {
            Program.OnAfterSetup(builder);
        }
        finally
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime currentLt &&
                currentLt.MainWindow != prevMain)
            {
                currentLt.MainWindow?.Close();
                currentLt.MainWindow = prevMain;
            }
        }

        Program.ConfigureDesktopLifetime(null);

        var ltEmpty = DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, FakeLifetimeProxy>();
        ((FakeLifetimeProxy)(object)ltEmpty).ArgsValue = [];
        Program.ConfigureDesktopLifetime(ltEmpty);
        ltEmpty.MainWindow.Should().BeOfType<MainWindow>();
        ltEmpty.MainWindow?.Close();

        var ltNullArgs = DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, FakeLifetimeProxy>();
        ((FakeLifetimeProxy)(object)ltNullArgs).ArgsValue = null;
        Program.ConfigureDesktopLifetime(ltNullArgs);
        ltNullArgs.MainWindow?.Close();

        var missingDoc = Path.Combine(Path.GetTempPath(), $"afg_prog_{Guid.NewGuid():N}.afg.json");
        var ltWithArg = DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, FakeLifetimeProxy>();
        ((FakeLifetimeProxy)(object)ltWithArg).ArgsValue = [missingDoc];
        Program.ConfigureDesktopLifetime(ltWithArg);
        ltWithArg.MainWindow.Should().BeOfType<MainWindow>();
        ltWithArg.MainWindow?.Close();
    }

    [AvaloniaFact]
    public async Task DesktopFileDialogService_AllMethods_ShouldHandleNullEmptyAndSelectedItems()
    {
        Action nullTopCtor = () => _ = new DesktopFileDialogService((Func<TopLevel?>)null!);
        nullTopCtor.Should().Throw<ArgumentNullException>();
        Action nullSpCtor = () => _ = new DesktopFileDialogService((Func<IStorageProvider?>)null!);
        nullSpCtor.Should().Throw<ArgumentNullException>();

        var nullSvc = new DesktopFileDialogService(() => (TopLevel?)null);
        (await nullSvc.OpenFileDialogAsync("Open")).Should().BeNull();
        (await nullSvc.OpenImageFileDialogAsync()).Should().BeNull();
        (await nullSvc.OpenMediaFileDialogAsync()).Should().BeNull();
        (await nullSvc.SaveFileDialogAsync("Save", "f.json", "json", "JSON")).Should().BeNull();
        (await nullSvc.OpenFolderDialogAsync("Folder")).Should().BeNull();

        var proxy = DispatchProxy.Create<IStorageProvider, FakeStorageProxy>();
        var state = (FakeStorageProxy)(object)proxy;
        var svc = new DesktopFileDialogService(() => proxy);

        // Cancelled / empty selection
        (await svc.OpenFileDialogAsync("Open")).Should().BeNull();
        (await svc.OpenImageFileDialogAsync()).Should().BeNull();
        (await svc.OpenMediaFileDialogAsync()).Should().BeNull();
        (await svc.SaveFileDialogAsync("Save", "f.json", "json", "JSON")).Should().BeNull();
        (await svc.OpenFolderDialogAsync("Folder")).Should().BeNull();

        // Selected file & folder
        var fakeFile = CreateFakeFile(@"C:\temp\demo.afg.json");
        var fakeFolder = CreateFakeFolder(@"C:\temp\out");
        state.FilesToReturn = [fakeFile];
        state.SaveFileToReturn = fakeFile;
        state.FoldersToReturn = [fakeFolder];

        (await svc.OpenFileDialogAsync("Open")).Should().Contain("demo.afg.json");
        (await svc.OpenImageFileDialogAsync()).Should().Contain("demo.afg.json");
        (await svc.OpenMediaFileDialogAsync()).Should().Contain("demo.afg.json");
        (await svc.SaveFileDialogAsync("Save", "f.json", "json", "JSON")).Should().Contain("demo.afg.json");
        (await svc.OpenFolderDialogAsync("Folder")).Should().Contain("out");

        state.YieldBeforeResult = true;
        (await svc.OpenFileDialogAsync("AsyncOpen")).Should().Contain("demo.afg.json");

        // Exercise non-null TopLevel lambda path
        var ownerWin = new Window { Width = 200, Height = 150 };
        ownerWin.Show();
        try
        {
            var topSvc = new DesktopFileDialogService(() => ownerWin);
            try { _ = await topSvc.OpenFileDialogAsync("Open"); } catch { /* Headless TopLevel may not support native picker */ }
        }
        finally
        {
            ownerWin.Close();
        }
    }

    [AvaloniaFact]
    public async Task DesktopClipboardService_ShouldHandleNullProviderAndWindowClipboard()
    {
        Action nullTopCtor = () => _ = new DesktopClipboardService((Func<TopLevel?>)null!);
        nullTopCtor.Should().Throw<ArgumentNullException>();
        Action nullCbCtor = () => _ = new DesktopClipboardService((Func<IClipboard?>)null!);
        nullCbCtor.Should().Throw<ArgumentNullException>();

        var nullSvc = new DesktopClipboardService(() => (TopLevel?)null);
        await nullSvc.SetTextAsync("ignored");
        (await nullSvc.GetTextAsync()).Should().BeNull();

        var nullCbSvc = new DesktopClipboardService((Func<IClipboard?>)(() => null));
        await nullCbSvc.SetTextAsync("ignored");
        (await nullCbSvc.GetTextAsync()).Should().BeNull();

        var win = new Window { Width = 200, Height = 150 };
        win.Show();
        try
        {
            var svc = new DesktopClipboardService(() => win);
            await svc.SetTextAsync("Hello AFG");
            _ = await svc.GetTextAsync();
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact]
    public void DesktopWindowsAndPreviewService_ShouldCoverAllConstructorsLifecycleAndBranches()
    {
        // MainWindow constructors
        var wDefault = new MainWindow();
        wDefault.Should().NotBeNull();
        wDefault.Close();

        var wMissing = new MainWindow(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".afg.json"));
        wMissing.Close();

        var tmpDoc = Path.Combine(Path.GetTempPath(), $"afg_mw_{Guid.NewGuid():N}.afg.json");
        var doc = FormDocument.CreateDefault("PreviewTestView");
        File.WriteAllText(tmpDoc, AfgSerializer.SerializeDocument(doc));
        try
        {
            var wValid = new MainWindow(tmpDoc);
            wValid.Show();
            wValid.Close();
        }
        finally
        {
            if (File.Exists(tmpDoc)) File.Delete(tmpDoc);
        }

        // DesktopPreviewWindowService validation & TopLevel ctor
        Action nullWinCtor = () => _ = new DesktopPreviewWindowService((Func<Window?>)null!);
        nullWinCtor.Should().Throw<ArgumentNullException>();

        var previewNullLambda = new DesktopPreviewWindowService((Func<TopLevel?>)null!);
        previewNullLambda.OpenOrFocusCodePreview(new MainViewModel());
        previewNullLambda.IsCodePreviewOpen.Should().BeTrue();
        previewNullLambda.OpenOrFocusFormPreview(doc);
        previewNullLambda.IsFormPreviewOpen.Should().BeTrue();

        var previewNullTop = new DesktopPreviewWindowService(() => (TopLevel?)null);
        previewNullTop.OpenOrFocusCodePreview(new MainViewModel());
        previewNullTop.IsCodePreviewOpen.Should().BeTrue();
        previewNullTop.OpenOrFocusFormPreview(doc);
        previewNullTop.IsFormPreviewOpen.Should().BeTrue();

        var owner = new Window { Width = 300, Height = 200 };
        owner.Show();

        var previewFromTop = new DesktopPreviewWindowService(() => (TopLevel?)owner);
        Action nullMainVm = () => previewFromTop.OpenOrFocusCodePreview(null!);
        nullMainVm.Should().Throw<ArgumentNullException>();
        Action nullDocOpen = () => previewFromTop.OpenOrFocusFormPreview((FormDocument)null!);
        nullDocOpen.Should().Throw<ArgumentNullException>();
        Action nullDocUpdate = () => previewFromTop.UpdateFormPreview((FormDocument)null!);
        nullDocUpdate.Should().Throw<ArgumentNullException>();
        Action nullProjOpen = () => previewFromTop.OpenOrFocusFormPreview((FormProjectDefinition)null!);
        nullProjOpen.Should().Throw<ArgumentNullException>();
        Action nullProjUpdate = () => previewFromTop.UpdateFormPreview((FormProjectDefinition)null!);
        nullProjUpdate.Should().Throw<ArgumentNullException>();

        // Update when closed -> no-op
        previewFromTop.IsCodePreviewOpen.Should().BeFalse();
        previewFromTop.IsFormPreviewOpen.Should().BeFalse();
        previewFromTop.UpdateCodePreview("v", "vm");
        previewFromTop.UpdateFormPreview(doc);

        var mainVm = new MainViewModel();
        // With owner window
        previewFromTop.OpenOrFocusCodePreview(mainVm);
        previewFromTop.IsCodePreviewOpen.Should().BeTrue();
        previewFromTop.UpdateCodePreview("class A{}", "class B{}");
        previewFromTop.OpenOrFocusCodePreview(mainVm); // Focus/activate branch

        var richDoc = doc with
        {
            CanvasWidth = 500,
            CanvasHeight = 400,
            MinWidth = 200,
            MinHeight = 150,
            MaxWidth = 1000,
            MaxHeight = 800,
            BackgroundColor = "#112233",
            WindowStartupLocation = AFG.Core.Enums.WindowStartupLocation.CenterScreen,
            WindowState = AFG.Core.Enums.WindowState.Normal
        };
        previewFromTop.OpenOrFocusFormPreview(richDoc);
        previewFromTop.IsFormPreviewOpen.Should().BeTrue();
        previewFromTop.UpdateFormPreview(richDoc with
        {
            CanvasWidth = 0,
            CanvasHeight = 0,
            MinWidth = null,
            MinHeight = null,
            MaxWidth = null,
            MaxHeight = null,
            BackgroundColor = "not-a-color",
            WindowStartupLocation = AFG.Core.Enums.WindowStartupLocation.CenterOwner,
            WindowState = AFG.Core.Enums.WindowState.Maximized
        });
        previewFromTop.UpdateFormPreview(richDoc with
        {
            WindowStartupLocation = AFG.Core.Enums.WindowStartupLocation.Manual,
            WindowState = AFG.Core.Enums.WindowState.Minimized
        });
        previewFromTop.UpdateFormPreview(richDoc with
        {
            WindowState = AFG.Core.Enums.WindowState.FullScreen
        });
        previewFromTop.OpenOrFocusFormPreview(richDoc); // Focus/activate branch

        owner.Close(); // closes owned preview windows and resets IsCodePreviewOpen/IsFormPreviewOpen

        // Without owner window (owner is null)
        var previewNoOwner = new DesktopPreviewWindowService(() => (Window?)null);
        previewNoOwner.OpenOrFocusCodePreview(mainVm);
        previewNoOwner.IsCodePreviewOpen.Should().BeTrue();
        previewNoOwner.OpenOrFocusFormPreview(doc);
        previewNoOwner.IsFormPreviewOpen.Should().BeTrue();

        // Clean up orphan preview windows
        if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt)
        {
            foreach (var w in lt.Windows.ToList()) w.Close();
        }
    }

    [AvaloniaFact]
    public void FormPreviewWindow_And_DesktopPreviewWindowService_ShouldSimulateMultiFormNavigation()
    {
        var navToDetail = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView");
        var navShowWin = new NavigationActionDefinition(NavigationMode.ShowWindow, "DetailView");
        var navShowDlg = new NavigationActionDefinition(NavigationMode.ShowDialog, "DetailView");
        var navMissing = new NavigationActionDefinition(NavigationMode.Navigate, "NonExistentView");
        var navBack = new NavigationActionDefinition(NavigationMode.GoBack);

        var mainDoc = FormDocument.CreateDefault("MainFormView") with
        {
            Title = "Main",
            RootNode = new AstNode
            {
                Id = "r1",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode { Id = "b1", Type = ControlType.Button, Content = "Nav", Events = [new("Click", "NavCmd", Navigation: navToDetail)] },
                    new AstNode { Id = "b2", Type = ControlType.Button, Content = "Win", Events = [new("Click", "WinCmd", Navigation: navShowWin)] },
                    new AstNode { Id = "b3", Type = ControlType.Button, Content = "Dlg", Events = [new("Click", "DlgCmd", Navigation: navShowDlg)] },
                    new AstNode { Id = "b4", Type = ControlType.Button, Content = "Miss", Events = [new("Click", "MissCmd", Navigation: navMissing)] }
                ]
            }
        };
        var detailDoc = FormDocument.CreateDefault("DetailView") with
        {
            Title = "Detail",
            RootNode = new AstNode
            {
                Id = "r2",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode { Id = "bb", Type = ControlType.Button, Content = "Back", Events = [new("Click", "BackCmd", Navigation: navBack)] }
                ]
            }
        };

        var project = new FormProjectDefinition
        {
            ProjectName = "PreviewApp",
            InitialFormName = "MainFormView",
            Documents = [mainDoc, detailDoc]
        };

        var dialogCalls = 0;
        var win = new FormPreviewWindow
        {
            TestShowDialogAsync = child =>
            {
                dialogCalls++;
                child.Close();
                return Task.CompletedTask;
            }
        };
        win.Show();
        try
        {
            win.LoadProject(project);
            win.Title.Should().Contain("MainFormView");
            var navBar = win.FindControl<Border>("PreviewNavBar");
            navBar.Should().NotBeNull();
            navBar!.IsVisible.Should().BeTrue();

            var canvas = (Canvas)win.PreviewScrollViewer.Content!;
            var buttons = canvas.Children.OfType<Button>().ToList();

            // Missing target is safe no-op
            buttons[3].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            win.Title.Should().Contain("MainFormView");

            // Navigate to DetailView
            buttons[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            win.Title.Should().Contain("DetailView");

            // GoBack via button inside DetailView
            var detailCanvas = (Canvas)win.PreviewScrollViewer.Content!;
            detailCanvas.Children.OfType<Button>().Single().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            win.Title.Should().Contain("MainFormView");

            // Navigate again & GoBack via PreviewBackButton
            ((Canvas)win.PreviewScrollViewer.Content!).Children.OfType<Button>().First().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            win.Title.Should().Contain("DetailView");
            win.FindControl<Button>("PreviewBackButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            win.Title.Should().Contain("MainFormView");

            // ShowWindow & ShowDialog
            ((Canvas)win.PreviewScrollViewer.Content!).Children.OfType<Button>().ElementAt(1).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ((Canvas)win.PreviewScrollViewer.Content!).Children.OfType<Button>().ElementAt(2).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            dialogCalls.Should().Be(1);

            win.ReloadProject(project);
        }
        finally
        {
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lt)
            {
                foreach (var w in lt.Windows.ToList()) w.Close();
            }
        }

        // DesktopPreviewWindowService project overloads (with and without owner window)
        var owner = new Window { Width = 300, Height = 200 };
        owner.Show();
        var serviceWithOwner = new DesktopPreviewWindowService(() => owner);
        serviceWithOwner.OpenOrFocusFormPreview(project);
        serviceWithOwner.IsFormPreviewOpen.Should().BeTrue();
        serviceWithOwner.UpdateFormPreview(project);
        owner.Close();

        var service = new DesktopPreviewWindowService(() => (Window?)null);
        service.UpdateFormPreview(project); // closed no-op
        service.OpenOrFocusFormPreview(project);
        service.IsFormPreviewOpen.Should().BeTrue();
        service.UpdateFormPreview(project);
        service.OpenOrFocusFormPreview(project);

        // Edge branches: empty project, missing active doc on ReloadProject, missing TargetFormName
        var emptyProj = new FormProjectDefinition { ProjectName = "Empty", Documents = [] };
        var edgeWin = new FormPreviewWindow();
        edgeWin.LoadProject(emptyProj);
        edgeWin.ReloadProject(emptyProj);
        edgeWin.LoadProject(project);
        edgeWin.ReloadProject(project with { Documents = [detailDoc], InitialFormName = "DetailView" });
        edgeWin.Title.Should().Contain("DetailView");
        edgeWin.Close();

        // MainWindow loading multi-form JSON file
        var tmpFile = Path.Combine(Path.GetTempPath(), $"afg_mw_multi_{Guid.NewGuid():N}.afg.json");
        try
        {
            File.WriteAllText(tmpFile, AfgSerializer.SerializeProject(project));
            var mw = new MainWindow(tmpFile);
            ((MainViewModel)mw.RootMainView.DataContext!).Project.Documents.Should().HaveCount(2);
            mw.Close();
        }
        finally
        {
            if (File.Exists(tmpFile)) File.Delete(tmpFile);
            if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lt)
            {
                foreach (var w in lt.Windows.ToList()) w.Close();
            }
        }
    }
}
