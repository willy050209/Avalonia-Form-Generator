using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Serialization;
using AFG.Shared.History;
using AFG.Shared.Models;
using AFG.Shared.Services;
using AFG.Shared.ViewModels;
using AFG.Shared.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FluentAssertions;

namespace AFG.UI.Tests.Shared;

public class MultiFormWorkflowTests
{
    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenPath { get; set; }
        public string? SavePath { get; set; }
        public string? FolderPath { get; set; }

        public Task<string?> OpenFileDialogAsync(string title, string filterExtension = "afg.json", string filterName = "AFG 表單模型") => Task.FromResult(OpenPath);
        public Task<string?> OpenImageFileDialogAsync(string title = "選擇圖片檔案") => Task.FromResult<string?>(null);
        public Task<string?> OpenMediaFileDialogAsync(string title = "選擇多媒體檔案") => Task.FromResult<string?>(null);
        public Task<string?> SaveFileDialogAsync(string title, string defaultFileName, string filterExtension, string filterName) => Task.FromResult(SavePath);
        public Task<string?> OpenFolderDialogAsync(string title) => Task.FromResult(FolderPath);
    }

    private sealed class FakePreviewWindowService : IPreviewWindowService
    {
        public bool IsCodePreviewOpen { get; set; }
        public bool IsFormPreviewOpen { get; set; }
        public FormProjectDefinition? LastOpenedProject { get; private set; }
        public FormProjectDefinition? LastUpdatedProject { get; private set; }

        public void OpenOrFocusCodePreview(MainViewModel mainVm) => IsCodePreviewOpen = true;
        public void OpenOrFocusFormPreview(FormDocument document) => IsFormPreviewOpen = true;
        public void OpenOrFocusFormPreview(FormProjectDefinition project) { IsFormPreviewOpen = true; LastOpenedProject = project; }
        public void UpdateCodePreview(string viewCode, string vmCode) { }
        public void UpdateFormPreview(FormDocument document) { }
        public void UpdateFormPreview(FormProjectDefinition project) => LastUpdatedProject = project;
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<(string Title, string Message, bool IsError)> Items { get; } = [];
        public void Show(string title, string message, bool isError = false) => Items.Add((title, message, isError));
    }

    [Fact]
    public void CanvasViewModel_SwitchDocument_ShouldPreserveIndependentHistories()
    {
        var canvas = new CanvasViewModel();
        var historyA = canvas.History;
        var btnItem = new ToolboxItem("Button", "Basic", ControlType.Button, "Btn");
        canvas.AddControlFromToolbox(btnItem, 20, 20);
        historyA.CanUndo.Should().BeTrue();
        var docA = canvas.Document;

        var docB = FormDocument.CreateDefault("SecondView");
        var historyB = new HistoryManager();
        canvas.SwitchDocument(docB, historyB);

        canvas.History.Should().BeSameAs(historyB);
        canvas.History.CanUndo.Should().BeFalse();
        canvas.Document.ViewClassName.Should().Be("SecondView");

        canvas.AddControlFromToolbox(btnItem, 40, 40);
        historyB.CanUndo.Should().BeTrue();

        canvas.SwitchDocument(docA, historyA);
        canvas.History.Should().BeSameAs(historyA);
        canvas.History.CanUndo.Should().BeTrue();
        canvas.Document.RootNode.Children.Should().HaveCount(1);
    }

    [Fact]
    public void EventItemViewModel_And_InspectorViewModel_ShouldSupportNavigationProperties()
    {
        var nav = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "SelectedId");
        var evtDef = new EventMappingDefinition("Click", "OpenCommand", IsAsync: false, Navigation: nav);

        var item = EventItemViewModel.FromDefinition(evtDef, ControlType.Button);
        item.NavigationMode.Should().Be(NavigationMode.Navigate);
        item.NavigationTargetFormName.Should().Be("DetailView");
        item.NavigationParameterExpression.Should().Be("SelectedId");
        item.IsNavigationTargetVisible.Should().BeTrue();
        item.IsNavigationParameterVisible.Should().BeTrue();
        item.ToDefinition().Navigation.Should().Be(nav);

        item.NavigationMode = NavigationMode.GoBack;
        item.IsNavigationTargetVisible.Should().BeFalse();
        item.IsNavigationParameterVisible.Should().BeFalse();
        item.ToDefinition().Navigation.Should().Be(new NavigationActionDefinition(NavigationMode.GoBack));

        item.NavigationMode = NavigationMode.None;
        item.IsNavigationTargetVisible.Should().BeFalse();
        item.ToDefinition().Navigation.Should().BeNull();

        var formEvtItem = EventItemViewModel.FromFormEventDefinition(evtDef);
        formEvtItem.NavigationMode.Should().Be(NavigationMode.Navigate);
        formEvtItem.NavigationTargetFormName.Should().Be("DetailView");

        var inspector = new InspectorViewModel();
        inspector.UpdateAvailableFormNames(["MainFormView", "DetailView"]);
        inspector.AvailableFormNames.Should().Equal("MainFormView", "DetailView");
        inspector.NavigationModeOptions.Should().Contain(NavigationMode.ShowDialog);

        var updatedNodes = new List<AstNode>();
        inspector.NodeUpdated += n => updatedNodes.Add(n);
        inspector.LoadNode(new AstNode { Id = "b1", Type = ControlType.Button, Events = [evtDef] });
        inspector.Events[0].NavigationTargetFormName = "MainFormView";
        updatedNodes.Should().NotBeEmpty();
        updatedNodes.Last().Events[0].Navigation!.TargetFormName.Should().Be("MainFormView");
    }

    [Fact]
    public async Task MainViewModel_MultiFormLifecycle_CascadeRename_SmartSave_And_Export_ShouldWork()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"AFG_MvmMulti_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dlg = new FakeFileDialogService();
        var prev = new FakePreviewWindowService();
        var notif = new FakeNotificationService();
        var vm = new MainViewModel(dlg, previewWindowService: prev, notificationService: notif);

        try
        {
            vm.Project.Documents.Should().HaveCount(1);
            vm.FormTabs.Should().HaveCount(1);
            vm.FormTabs[0].IsInitialForm.Should().BeTrue();
            vm.FormTabs[0].IsActive.Should().BeTrue();

            // Cannot delete last remaining form
            vm.DeleteFormCommand.Execute(vm.ActiveFormName);
            vm.Project.Documents.Should().HaveCount(1);

            // Add second form & switch
            vm.AddFormCommand.Execute(null);
            vm.Project.Documents.Should().HaveCount(2);
            var secondName = vm.ActiveFormName;
            secondName.Should().NotBe("MainFormView");
            vm.Inspector.AvailableFormNames.Should().Contain(["MainFormView", secondName]);

            // Add navigation button on MainFormView pointing to secondName
            vm.SwitchFormCommand.Execute("MainFormView");
            var btn = new ToolboxItem("Button", "Basic", ControlType.Button, "NavBtn");
            vm.Canvas.AddControlFromToolbox(btn, 10, 10);
            var addedBtn = vm.Canvas.Document.RootNode.Children.Last();
            vm.Canvas.UpdateNodeProperties(addedBtn with
            {
                Events =
                [
                    new EventMappingDefinition(
                        "Click",
                        "GoSecondCommand",
                        Navigation: new NavigationActionDefinition(NavigationMode.Navigate, secondName, "ItemId"))
                ]
            });
            // Also add form-level event pointing to secondName
            vm.Canvas.UpdateFormProperties(vm.Canvas.Document with
            {
                Events =
                [
                    new EventMappingDefinition(
                        "Loaded",
                        "AutoNavCommand",
                        Navigation: new NavigationActionDefinition(NavigationMode.ShowWindow, secondName))
                ]
            });

            // Duplicate second form
            vm.DuplicateFormCommand.Execute(secondName);
            vm.Project.Documents.Should().HaveCount(3);
            var dupName = vm.ActiveFormName;

            // Set second form as initial, then cascade rename via dialog
            vm.SetInitialFormCommand.Execute(secondName);
            vm.Project.InitialFormName.Should().Be(secondName);
            vm.OpenRenameFormDialogCommand.Execute(secondName);
            vm.RenameFormInput = "OrdersDetailView";
            vm.ApplyRenameFormCommand.Execute(null);
            vm.IsRenameFormDialogVisible.Should().BeFalse();

            // Verify 4-point cascade rename
            vm.Project.InitialFormName.Should().Be("OrdersDetailView");
            var mainDoc = vm.Project.Documents.Single(d => d.ViewClassName == "MainFormView");
            mainDoc.RootNode.Children[0].Events[0].Navigation!.TargetFormName.Should().Be("OrdersDetailView");
            mainDoc.Events[0].Navigation!.TargetFormName.Should().Be("OrdersDetailView");
            vm.Project.Documents.Single(d => d.ViewClassName == "OrdersDetailView").ViewModelClassName.Should().Be("OrdersDetailViewModel");

            // Rename via Inspector.FormViewClassName triggers cascade rename too
            vm.SwitchFormCommand.Execute("OrdersDetailView");
            vm.Inspector.FormViewClassName = "OrderEditorView";
            vm.Project.InitialFormName.Should().Be("OrderEditorView");
            vm.Project.Documents.Single(d => d.ViewClassName == "MainFormView").RootNode.Children[0].Events[0].Navigation!.TargetFormName
                .Should().Be("OrderEditorView");

            // Close rename dialog cancel branch
            vm.OpenRenameFormDialogCommand.Execute("OrderEditorView");
            vm.CloseRenameFormDialogCommand.Execute(null);
            vm.IsRenameFormDialogVisible.Should().BeFalse();

            // Delete initial form reassigns InitialFormName
            vm.DeleteFormCommand.Execute("OrderEditorView");
            vm.Project.Documents.Should().HaveCount(2);
            vm.Project.InitialFormName.Should().NotBe("OrderEditorView");
            vm.ValidationErrorCount.Should().BeGreaterThan(0); // AFG405 for broken nav target

            // Smart save: >1 form saves FormProjectDefinition JSON
            var multiPath = Path.Combine(tempDir, "multi.afg.json");
            dlg.SavePath = multiPath;
            await vm.SaveDocumentCommand.ExecuteAsync(null);
            var multiJson = await File.ReadAllTextAsync(multiPath, TestContext.Current.CancellationToken);
            multiJson.Should().Contain("\"documents\"");

            // Open multi-form file in fresh MainViewModel
            dlg.OpenPath = multiPath;
            var vm2 = new MainViewModel(dlg, previewWindowService: prev, notificationService: notif);
            await vm2.OpenDocumentCommand.ExecuteAsync(null);
            vm2.Project.Documents.Should().HaveCount(2);

            // Smart save: single form saves legacy FormDocument JSON (no "documents")
            vm2.DeleteFormCommand.Execute(dupName);
            vm2.Project.Documents.Should().HaveCount(1);
            var singlePath = Path.Combine(tempDir, "single.afg.json");
            dlg.SavePath = singlePath;
            await vm2.SaveDocumentCommand.ExecuteAsync(null);
            var singleJson = await File.ReadAllTextAsync(singlePath, TestContext.Current.CancellationToken);
            singleJson.Should().NotContain("\"documents\"");

            // Preview uses FormProjectDefinition overloads
            vm2.OpenFormPreview();
            prev.LastOpenedProject.Should().NotBeNull();
            vm2.Canvas.AddControlFromToolbox(btn, 5, 5);
            prev.LastUpdatedProject.Should().NotBeNull();

            // Export uses ExportMultiFormToFolderAsync
            var exportDir = Path.Combine(tempDir, "exported");
            dlg.FolderPath = exportDir;
            await vm.ExportFullProjectCommand.ExecuteAsync(null);
            Directory.GetFiles(exportDir, "*View.cs", SearchOption.AllDirectories).Length.Should().BeGreaterThanOrEqualTo(2);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }

    [AvaloniaFact]
    public void FormRuntimePreviewBuilder_ShouldInvokeNavigationCallbackOnButtonClick()
    {
        var navAction = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "OrderId");
        var doc = FormDocument.CreateDefault("MainFormView") with
        {
            RootNode = new AstNode
            {
                Id = "root",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "btn_nav",
                        Type = ControlType.Button,
                        Content = "Go",
                        Events = [new EventMappingDefinition("Click", "GoCommand", Navigation: navAction)]
                    }
                ]
            }
        };

        NavigationActionDefinition? received = null;
        var tree = FormRuntimePreviewBuilder.BuildRuntimeControlTree(doc, nav => received = nav) as Canvas;
        tree.Should().NotBeNull();
        var btn = tree!.Children.OfType<Button>().Single();
        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        received.Should().Be(navAction);

        // Legacy 1-arg overload still works
        var legacyTree = FormRuntimePreviewBuilder.BuildRuntimeControlTree(doc);
        legacyTree.Should().BeOfType<Canvas>();
    }

    [AvaloniaFact]
    public void MainView_And_InspectorView_ShouldRenderMultiFormTabBarAndNavigationEditor()
    {
        var vm = new MainViewModel();
        vm.AddFormCommand.Execute(null);
        vm.SwitchFormCommand.Execute("MainFormView");
        var btn = new ToolboxItem("Button", "Basic", ControlType.Button, "Btn");
        vm.Canvas.AddControlFromToolbox(btn, 10, 10);
        vm.Canvas.SelectNode(vm.Canvas.Document.RootNode.Children.Last().Id);
        vm.Inspector.AddEventCommand.Execute(null);
        vm.Inspector.Events[0].NavigationMode = NavigationMode.Navigate;

        var view = new MainView { DataContext = vm };
        var win = new Window { Width = 1280, Height = 800, Content = view };
        win.Show();
        try
        {
            win.Measure(new Size(1280, 800));
            win.Arrange(new Rect(0, 0, 1280, 800));
            Dispatcher.UIThread.RunJobs();

            var tabBar = view.FindControl<ItemsControl>("FormTabsControl");
            tabBar.Should().NotBeNull();
            vm.FormTabs.Should().HaveCount(2);
        }
        finally
        {
            win.Close();
        }
    }

    [Fact]
    public void MainViewModel_And_Inspector_MultiFormEdgeBranches_ShouldBeCovered()
    {
        var vm = new MainViewModel(); // null services
        Action nullLoad = () => vm.LoadProject(null!);
        nullLoad.Should().Throw<ArgumentNullException>();

        // LoadProject with empty Documents normalizes to default single document
        vm.LoadProject(new FormProjectDefinition { ProjectName = "EmptyApp", Documents = [] });
        vm.Project.Documents.Should().HaveCount(1);

        // Invalid / missing / no-op commands
        vm.DuplicateFormCommand.Execute("NonExistentView");
        vm.DeleteFormCommand.Execute("NonExistentView");
        vm.SetInitialFormCommand.Execute("NonExistentView");
        vm.SwitchFormCommand.Execute(null);
        vm.SwitchFormCommand.Execute("NonExistentView");
        vm.SwitchFormCommand.Execute(vm.ActiveFormName);
        vm.OpenRenameFormDialogCommand.Execute("NonExistentView");
        vm.OpenRenameFormDialogCommand.Execute(null);
        vm.ApplyRenameFormCommand.Execute(null); // same name -> true
        vm.RenameForm("", "ValidView").Should().BeFalse();
        vm.RenameForm("MainFormView", "").Should().BeFalse();
        vm.RenameForm("MainFormView", "123Invalid").Should().BeFalse();
        vm.RenameForm("MissingView", "ValidView").Should().BeFalse();

        // Duplicate twice to hit Copy & Copy2 naming branch
        vm.DuplicateFormCommand.Execute(null);
        var copy1 = vm.ActiveFormName;
        vm.SwitchFormCommand.Execute("MainFormView");
        vm.DuplicateFormCommand.Execute("MainFormView");
        var copy2 = vm.ActiveFormName;
        copy2.Should().NotBe(copy1);

        // Collision & renaming inactive non-initial form
        vm.RenameForm("MainFormView", copy1).Should().BeFalse();
        vm.RenameForm(copy1, "RenamedInactiveView").Should().BeTrue();
        vm.SetInitialFormCommand.Execute(null);

        // Invalid Inspector.FormViewClassName rolls back via Inspector.LoadDocument
        vm.Inspector.FormViewClassName = "99BadName";
        vm.ActiveFormName.Should().Be(copy2);

        // Delete active non-initial form & verify FormTabItemViewModel properties
        vm.SetInitialFormCommand.Execute("MainFormView");
        vm.DeleteFormCommand.Execute(null);
        vm.FormTabs.Should().NotBeEmpty();
        _ = vm.FormTabs[0].Title;
        _ = vm.FormTabs[0].IsActive;
        _ = vm.FormTabs[0].IsInitialForm;
        _ = vm.FormTabs[0].ViewClassName;

        // Rename dialog cancel/invalid input
        vm.OpenRenameFormDialogCommand.Execute("MainFormView");
        vm.RenameFormInput = "123Bad";
        vm.ApplyRenameFormCommand.Execute(null);
        vm.IsRenameFormDialogVisible.Should().BeTrue();
        vm.CloseRenameFormDialogCommand.Execute(null);

        // FormEvents navigation round-trip & Inspector empty nav fields
        vm.Inspector.AddFormEventCommand.Execute(null);
        var fe = vm.Inspector.FormEvents.Last();
        fe.NavigationMode = NavigationMode.ShowDialog;
        fe.NavigationTargetFormName = "";
        fe.NavigationParameterExpression = "";
        fe.ToDefinition().Navigation.Should().Be(new NavigationActionDefinition(NavigationMode.ShowDialog, null, null));
        vm.Inspector.RemoveFormEventCommand.Execute(fe);
        vm.Inspector.UpdateAvailableFormNames(["MainFormView", "RenamedInactiveView"]);
        vm.Inspector.UpdateAvailableFormNames(["MainFormView", "RenamedInactiveView"]); // identical sequence no-op

        // Duplicate notification with non-null notification service
        var notif = new FakeNotificationService();
        var vmNotif = new MainViewModel(notificationService: notif);
        vmNotif.DeleteFormCommand.Execute(null); // cannot delete last form notification
        vmNotif.RenameForm("MainFormView", "123Bad").Should().BeFalse();
        vmNotif.AddFormCommand.Execute(null);
        vmNotif.RenameForm("MainFormView", vmNotif.ActiveFormName).Should().BeFalse();
        notif.Items.Count(i => i.IsError).Should().BeGreaterThanOrEqualTo(3);

        // FormRuntimePreviewBuilder with NavigationMode.None & non-nav events
        var docWithNone = FormDocument.CreateDefault("NoneNavView") with
        {
            RootNode = new AstNode
            {
                Id = "r",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "b",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "PlainCommand", Navigation: new NavigationActionDefinition(NavigationMode.None))]
                    }
                ]
            }
        };
        _ = FormRuntimePreviewBuilder.BuildRuntimeControlTree(docWithNone, _ => { });
    }

    [AvaloniaFact]
    public void Shared_RemainingCoverageBranches_ShouldBeCovered()
    {
        // 1. CanvasViewModel LoadDocument & SwitchDocument ProjectName branches (with/without View suffix, explicit ProjectName)
        var canvas = new CanvasViewModel();
        canvas.LoadDocument(FormDocument.CreateDefault("PlainApp") with { ProjectName = null });
        canvas.ExportProjectName.Should().Be("PlainAppApp");
        canvas.SwitchDocument(FormDocument.CreateDefault("OtherPlain") with { ProjectName = null }, new HistoryManager());
        canvas.ExportProjectName.Should().Be("OtherPlainApp");
        canvas.SwitchDocument(FormDocument.CreateDefault("NamedView") with { ProjectName = "CustomName" }, new HistoryManager());
        canvas.ExportProjectName.Should().Be("CustomName");

        // 2. DesignCanvas TryPatchElements for Slider & ProgressBar (with Value and null Value)
        var dcVm = new CanvasViewModel();
        dcVm.LoadDocument(FormDocument.CreateDefault("PatchDoc") with
        {
            RootNode = new AstNode
            {
                Id = "root",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode { Id = "sl1", Type = ControlType.Slider, Value = 25 },
                    new AstNode { Id = "pb1", Type = ControlType.ProgressBar, Value = 60 },
                    new AstNode { Id = "cb1", Type = ControlType.CheckBox, Content = "C1", IsChecked = true },
                    new AstNode { Id = "rb1", Type = ControlType.RadioButton, Content = "R1", IsChecked = false }
                ]
            }
        });
        var dc = new AFG.Shared.Controls.DesignCanvas { ViewModel = dcVm };
        var dcWin = new Window { Width = 800, Height = 600, Content = dc };
        dcWin.Show();
        try
        {
            dcWin.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[0] with { Value = 75 });
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[0] with { Value = null });
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[1] with { Value = 90 });
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[1] with { Value = null });
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[2] with { Content = "C2", IsChecked = false });
            dcVm.UpdateNodeProperties(dcVm.Document.RootNode.Children[3] with { Content = "R2", IsChecked = true });
            dcWin.UpdateLayout();
        }
        finally
        {
            dcWin.Close();
        }

        // 3. ToolboxView OnListBoxPointerCaptureLost direct coverage (dragging w/ VM, dragging w/ null, non-dragging)
        var tbVm = new ToolboxViewModel();
        var tbView = new ToolboxView { DataContext = tbVm };
        var onCapLost = typeof(ToolboxView).GetMethod("OnListBoxPointerCaptureLost", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var isDraggingField = typeof(ToolboxView).GetField("_isDragging", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var pointer = new Avalonia.Input.Pointer(2, Avalonia.Input.PointerType.Mouse, true);
        var capArgs = new Avalonia.Input.PointerCaptureLostEventArgs(tbView, pointer);
        isDraggingField.SetValue(tbView, true);
        onCapLost.Invoke(tbView, [tbView, capArgs]);
        tbView.DataContext = null;
        isDraggingField.SetValue(tbView, true);
        onCapLost.Invoke(tbView, [tbView, capArgs]);
        isDraggingField.SetValue(tbView, false);
        onCapLost.Invoke(tbView, [tbView, capArgs]);

        // 4. MainViewModel missing _formHistories fallback, non-View DuplicateForm/AddForm loop, blank Title/ProjectName/RootNs
        var vm = new MainViewModel();
        var histories = (Dictionary<string, HistoryManager>)typeof(MainViewModel)
            .GetField("_formHistories", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(vm)!;

        vm.LoadProject(new FormProjectDefinition
        {
            ProjectName = "BaseProj",
            RootNamespace = "BaseNs",
            InitialFormName = "Dashboard",
            Documents =
            [
                FormDocument.CreateDefault("Dashboard") with { ViewModelClassName = "DashboardVM", Title = "", ProjectName = null, RootNamespace = "" },
                FormDocument.CreateDefault("Form2View") with { ViewModelClassName = "Form2ViewModel", Title = "F2" }
            ]
        });
        vm.AddFormCommand.Execute(null); // skips existing Form2View -> Form3View
        vm.SwitchFormCommand.Execute("Dashboard");
        vm.DuplicateFormCommand.Execute("Dashboard"); // non-View suffix

        histories.Clear();
        vm.SwitchFormCommand.Execute("Form2View"); // recreates missing history on SwitchForm
        histories.Clear();
        vm.RenameForm("Form2View", "RenamedTwoView").Should().BeTrue(); // recreates missing history on RenameForm
        histories.Clear();
        vm.DeleteFormCommand.Execute("RenamedTwoView"); // deletes active form when nextInitial history is missing
        vm.ApplyRenameFormCommand.Execute(null); // _renameTargetFormName == null fallback to ActiveFormName
    }
}
