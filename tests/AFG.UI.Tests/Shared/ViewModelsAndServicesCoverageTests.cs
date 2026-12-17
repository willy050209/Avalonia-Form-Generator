using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Models.Logic;
using AFG.Core.Serialization;
using AFG.Shared.Controls;
using AFG.Shared.History;
using AFG.Shared.Models;
using AFG.Shared.Services;
using AFG.Shared.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FluentAssertions;
using CoreBindingMode = AFG.Core.Enums.BindingMode;
using CoreStretch = AFG.Core.Enums.Stretch;

namespace AFG.UI.Tests.Shared;

public class ViewModelsAndServicesCoverageTests
{
    private static AstNode Node(ControlType type) => new() { Type = type };

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenPath { get; set; }
        public string? ImagePath { get; set; }
        public string? MediaPath { get; set; }
        public string? SavePath { get; set; }
        public string? FolderPath { get; set; }
        public Exception? ThrowOnCall { get; set; }

        public Task<string?> OpenFileDialogAsync(string title, string filterExtension = "afg.json", string filterName = "AFG 表單模型")
            => ThrowOnCall is not null ? Task.FromException<string?>(ThrowOnCall) : Task.FromResult(OpenPath);

        public Task<string?> OpenImageFileDialogAsync(string title = "選擇圖片檔案")
            => ThrowOnCall is not null ? Task.FromException<string?>(ThrowOnCall) : Task.FromResult(ImagePath);

        public Task<string?> OpenMediaFileDialogAsync(string title = "選擇多媒體檔案")
            => ThrowOnCall is not null ? Task.FromException<string?>(ThrowOnCall) : Task.FromResult(MediaPath);

        public Task<string?> SaveFileDialogAsync(string title, string defaultFileName, string filterExtension, string filterName)
            => ThrowOnCall is not null ? Task.FromException<string?>(ThrowOnCall) : Task.FromResult(SavePath);

        public Task<string?> OpenFolderDialogAsync(string title)
            => ThrowOnCall is not null ? Task.FromException<string?>(ThrowOnCall) : Task.FromResult(FolderPath);
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public string? LastText { get; private set; }
        public Task SetTextAsync(string text) { LastText = text; return Task.CompletedTask; }
        public Task<string?> GetTextAsync() => Task.FromResult(LastText);
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<(string Title, string Message, bool IsError)> Notifications { get; } = [];
        public void Show(string title, string message, bool isError = false) => Notifications.Add((title, message, isError));
    }

    private sealed class FakePreviewWindowService : IPreviewWindowService
    {
        public bool IsCodePreviewOpen { get; set; }
        public bool IsFormPreviewOpen { get; set; }
        public int UpdateCodeCount { get; private set; }
        public int UpdateFormCount { get; private set; }

        public void OpenOrFocusCodePreview(MainViewModel mainVm) => IsCodePreviewOpen = true;
        public void OpenOrFocusFormPreview(FormDocument document) => IsFormPreviewOpen = true;
        public void UpdateCodePreview(string viewCode, string vmCode) => UpdateCodeCount++;
        public void UpdateFormPreview(FormDocument document) => UpdateFormCount++;
    }

    [Fact]
    public void Models_TreeNode_And_VisualTree_ShouldCoverAllPropertiesAndBranches()
    {
        // CanvasPreset
        CanvasPreset.Custom.IsCustom.Should().BeTrue();
        CanvasPreset.Custom.ToString().Should().Contain("Custom");
        var desktopPreset = CanvasPreset.Presets.First(p => !p.IsCustom);
        desktopPreset.ToString().Should().Contain(desktopPreset.AspectRatio);
        desktopPreset.IsMobile.Should().BeFalse();

        // ToolboxItem record properties
        var tbItem = new ToolboxItem("Btn", "Basic", ControlType.Button, "Btn", 120, 35, "Go");
        tbItem.Category.Should().Be("Basic");
        tbItem.DefaultWidth.Should().Be(120);
        tbItem.DefaultHeight.Should().Be(35);

        // TreeNodeViewModel null checks & all IconGlyph switch cases
        Action nullTree = () => _ = new TreeNodeViewModel(null!);
        nullTree.Should().Throw<ArgumentNullException>();

        var root = new AstNode { Id = "root001", Name = "", Type = ControlType.Canvas };
        var treeNode = new TreeNodeViewModel(root);
        treeNode.DisplayTitle.Should().Contain("Canvas");

        Action nullUpdate = () => treeNode.UpdateNode(null!);
        nullUpdate.Should().Throw<ArgumentNullException>();

        ControlType[] allGlyphTypes =
        [
            ControlType.Grid, ControlType.Canvas, ControlType.StackPanel, ControlType.Button,
            ControlType.TextBox, ControlType.TextBlock, ControlType.CheckBox, ControlType.RadioButton,
            ControlType.ComboBox, ControlType.Border, ControlType.Slider
        ];
        foreach (var ct in allGlyphTypes)
        {
            var n = new AstNode { Id = $"id_{ct}", Name = $"Named_{ct}", Type = ct };
            var tn = new TreeNodeViewModel(n);
            tn.IconGlyph.Should().NotBeNullOrEmpty();
            tn.DisplayTitle.Should().Be($"Named_{ct} ({ct})");
        }

        // VisualTreeViewModel
        var vt = new VisualTreeViewModel();
        Action nullRebuild = () => vt.RebuildFromDocument(null!);
        nullRebuild.Should().Throw<ArgumentNullException>();

        vt.SyncSelection("anything"); // Root is null
        vt.SelectedItem.Should().BeNull();

        string? lastSelected = null;
        vt.SelectionChanged += id => lastSelected = id;

        var child1 = Node(ControlType.Button) with { Id = "btn_1", Name = "btn1" };
        var child2 = Node(ControlType.TextBox) with { Id = "txt_2", Name = "txt2" };
        var panel = Node(ControlType.StackPanel) with
        {
            Id = "stk_1",
            Name = "stk1",
            Children = [child1, child2]
        };
        var doc = FormDocument.CreateDefault("VtForm");
        doc = doc with { RootNode = doc.RootNode with { Children = [panel] } };

        vt.RebuildFromDocument(doc);
        vt.Root.Should().NotBeNull();
        vt.Root!.UpdateNode(doc.RootNode);

        vt.SyncSelection(null);
        vt.SyncSelection("txt_2");
        vt.SelectedItem.Should().NotBeNull();
        lastSelected.Should().Be("txt_2");

        vt.SyncSelection("missing_id");
        vt.SelectedItem.Should().BeNull();
        lastSelected.Should().BeNull();
    }

    [Fact]
    public void HistoryManager_And_SnappingEngine_ShouldCoverAllBranches()
    {
        var history = new HistoryManager(maxHistoryCount: 2); // min clamped to 5
        Action pushNull = () => history.PushSnapshot(null!);
        pushNull.Should().Throw<ArgumentNullException>();

        var d0 = FormDocument.CreateDefault("D0");
        history.Undo(d0).Should().BeNull();
        history.Redo(d0).Should().BeNull();

        history.PushSnapshot(d0);
        history.PushSnapshot(d0); // duplicate snapshot skipped
        history.CanUndo.Should().BeTrue();
        history.CanRedo.Should().BeFalse();

        // Push > 5 items to trigger capacity trimming
        for (int i = 1; i <= 7; i++)
        {
            history.PushSnapshot(FormDocument.CreateDefault($"D{i}"));
        }

        var dCurrent = FormDocument.CreateDefault("DCurrent");
        var undone = history.Undo(dCurrent);
        undone.Should().NotBeNull();
        history.CanRedo.Should().BeTrue();

        var redone = history.Redo(undone!);
        redone.Should().NotBeNull();

        history.Clear();
        history.CanUndo.Should().BeFalse();
        history.CanRedo.Should().BeFalse();

        // SnappingEngine
        SnappingEngine.SnapToGrid(13.0, 0).Should().Be(13.0);
        SnappingEngine.SnapToGrid(13.0, -5).Should().Be(13.0);
        SnappingEngine.SnapToGrid(13.0, 8.0).Should().Be(16.0);

        var targets = new List<AstNode>
        {
            new() { Id = "t1", CanvasLeft = 100, CanvasTop = 100, Width = 80, Height = 40 },
            new() { Id = "t2", CanvasLeft = null, CanvasTop = null, Width = null, Height = null }
        };

        // Disable grid snap, hit left & top edges
        var sEdge = SnappingEngine.CalculateSnap(102, 98, 80, 40, targets, snapThreshold: 6, gridSize: 8, snapToGrid: false);
        sEdge.Left.Should().Be(100);
        sEdge.Top.Should().Be(100);
        sEdge.GuideLines.Should().NotBeEmpty();

        // Hit center X (otherCenterX = 140 => rawCenterX ~ 140 => width 40 => rawLeft ~ 120) & center Y (otherCenterY = 120 => height 20 => rawTop ~ 110)
        var sCenter = SnappingEngine.CalculateSnap(121, 109, 40, 20, targets, snapThreshold: 6, gridSize: 8, snapToGrid: true);
        sCenter.Left.Should().Be(120);
        sCenter.Top.Should().Be(110);

        // Hit right edge (otherRight = 180 => width 50 => rawLeft ~ 130) & bottom edge (otherBottom = 140 => height 10 => rawTop ~ 130)
        var sRightBottom = SnappingEngine.CalculateSnap(131, 129, 50, 10, targets, snapThreshold: 6, gridSize: 8, snapToGrid: false);
        sRightBottom.Left.Should().Be(130);
        sRightBottom.Top.Should().Be(130);

        // Grid snap miss branch (threshold 1.0, raw 13.0 vs grid 16.0 -> diff 3 > 1)
        var sMiss = SnappingEngine.CalculateSnap(13.0, 13.0, 20, 20, targets, snapThreshold: 1.0, gridSize: 8.0, snapToGrid: true);
        sMiss.Left.Should().Be(13.0);
        sMiss.Top.Should().Be(13.0);
    }

    [AvaloniaFact]
    public void CSharpSyntaxColorizer_ShouldColorizeAllTokenTypesAndLanguages()
    {
        Action nullInlines = () => CSharpSyntaxColorizer.PopulateInlines(null!, "x");
        nullInlines.Should().Throw<ArgumentNullException>();

        var tb = new TextBlock();
        CSharpSyntaxColorizer.PopulateInlines(tb.Inlines!, null);
        tb.Inlines!.Should().BeEmpty();
        CSharpSyntaxColorizer.PopulateInlines(tb.Inlines!, "");
        tb.Inlines!.Should().BeEmpty();

        const string sample = """
            // C# comment
            ' VB comment
            (* F# comment *)
            public class MyView : UserControl
            {
                private string _s = "hello \"world\"";
                let num = 42.5;
                var x = myObj.DoWork(10) + localVar;
            }
            """;
        CSharpSyntaxColorizer.PopulateInlines(tb.Inlines!, sample);
        tb.Inlines!.Count.Should().BeGreaterThan(20);
    }

    [AvaloniaFact]
    public void FormRuntimePreviewBuilder_ShouldMaterializeAllControlTypesAndProperties()
    {
        Action nullDoc = () => _ = FormRuntimePreviewBuilder.BuildRuntimeControlTree(null!);
        nullDoc.Should().Throw<ArgumentNullException>();
        FormRuntimePreviewBuilder.CreateRuntimeControl(null!).Should().BeNull();

        foreach (var nvt in new[]
        {
            ControlType.DispatcherTimer, ControlType.BackgroundWorker, ControlType.BluetoothClient,
            ControlType.SerialPortService, ControlType.OpenFileDialog, ControlType.SaveFileDialog,
            ControlType.MessageBox, ControlType.LogicFunction
        })
        {
            FormRuntimePreviewBuilder.IsNonVisualComponent(nvt).Should().BeTrue();
            FormRuntimePreviewBuilder.CreateRuntimeControl(Node(nvt)).Should().BeNull();
        }

        // Valid tiny PNG image file for PictureBox loaded branch
        var pngPath = Path.Combine(Path.GetTempPath(), $"afg_rt_{Guid.NewGuid():N}.png");
        try
        {
            using (var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(16, 16)))
            {
#pragma warning disable CS0618
                bmp.Save(pngPath);
#pragma warning restore CS0618
            }

            var gridChildren = ImmutableList.Create(
                Node(ControlType.Button) with
                {
                    Name = "BtnStyled",
                    Text = null,
                    Content = "Go",
                    FontSize = 14,
                    FontWeight = "Bold",
                    Foreground = "#FF0000",
                    Background = "#EEEEEE",
                    BorderBrush = "#111111",
                    BorderThickness = ThicknessModel.Uniform(1),
                    Padding = ThicknessModel.Uniform(2),
                    CornerRadius = CornerRadiusModel.Uniform(4),
                    BoxShadow = new BoxShadowModel(0, 2, 4, 0, "#40000000", false),
                    GridRow = 1,
                    GridColumn = 1,
                    GridRowSpan = 2,
                    GridColumnSpan = 2,
                    MinWidth = 20,
                    MinHeight = 20,
                    MaxWidth = 400,
                    MaxHeight = 200
                },
                Node(ControlType.TextBox) with
                {
                    Name = "TxtRight",
                    Text = "hi",
                    Watermark = "enter",
                    HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Right,
                    CustomProperties = ImmutableDictionary<string, string>.Empty.Add("TextAlignment", "Center"),
                    BorderThickness = ThicknessModel.Uniform(1),
                    CornerRadius = CornerRadiusModel.Uniform(2),
                    BoxShadow = new BoxShadowModel(0, 1, 2, 0, "#80000000", false)
                },
                Node(ControlType.TextBlock) with
                {
                    Name = "LblCenter",
                    Text = null,
                    Content = "Label",
                    FontSize = 12,
                    FontWeight = "SemiBold",
                    Foreground = "#00FF00",
                    HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Center
                },
                Node(ControlType.TextBlock) with
                {
                    Text = "CustomAlign",
                    CustomProperties = ImmutableDictionary<string, string>.Empty.Add("TextAlignment", "Right")
                },
                Node(ControlType.Button) with { Width = null, Height = null },
                Node(ControlType.TextBox) with
                {
                    HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Left,
                    Width = 100,
                    Height = 30
                },
                Node(ControlType.TextBox) with
                {
                    HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Center
                },
                Node(ControlType.TextBlock) with
                {
                    HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Stretch
                },
                Node(ControlType.Border) with { Children = [Node(ControlType.DispatcherTimer)] },
                Node(ControlType.ScrollViewer) with { Children = [Node(ControlType.DispatcherTimer)] },
                Node(ControlType.Button) with { Dock = (DockPosition)99 },
                Node(ControlType.CheckBox) with { Content = null, Text = null, IsChecked = true },
                Node(ControlType.CheckBox) with { Content = null, Text = "Chk", IsChecked = true },
                Node(ControlType.RadioButton) with { Content = null, Text = null, IsChecked = false },
                Node(ControlType.ComboBox) with { Watermark = "Pick" },
                Node(ControlType.ComboBox) with { Watermark = "" },
                Node(ControlType.ListBox),
                Node(ControlType.DatePicker),
                Node(ControlType.TimePicker),
                Node(ControlType.Slider) with { Minimum = 1, Maximum = 10, Value = 5, CornerRadius = CornerRadiusModel.Uniform(2) },
                Node(ControlType.ProgressBar) with { Minimum = 0, Maximum = 100, Value = 75 }
            );

            var grid = Node(ControlType.Grid) with
            {
                AutoSize = true,
                RowDefinitions = [new GridLengthModel(1, AFG.Core.Enums.GridUnitType.Star), GridLengthModel.Auto],
                ColumnDefinitions = [GridLengthModel.Auto, new GridLengthModel(2, AFG.Core.Enums.GridUnitType.Star)],
                Children = gridChildren
            };

            var stack = Node(ControlType.StackPanel) with
            {
                Orientation = null,
                Children = [Node(ControlType.DispatcherTimer), Node(ControlType.Button) with { AutoSize = true }]
            };

            var dock = Node(ControlType.DockPanel) with
            {
                Background = "#222222",
                Children =
                [
                    Node(ControlType.Button) with { Dock = DockPosition.Top },
                    Node(ControlType.Button) with { Dock = DockPosition.Right },
                    Node(ControlType.Button) with { Dock = DockPosition.Bottom },
                    Node(ControlType.Button) with { Dock = DockPosition.Left },
                    Node(ControlType.Button) with { Dock = null }
                ]
            };

            var wrap = Node(ControlType.WrapPanel) with
            {
                Orientation = null,
                Children = [Node(ControlType.Button)]
            };

            var borderBox = Node(ControlType.Border) with
            {
                Padding = ThicknessModel.Uniform(4),
                Background = "#333333",
                BorderBrush = "#FFFFFF",
                BorderThickness = ThicknessModel.Uniform(2),
                CornerRadius = CornerRadiusModel.Uniform(6),
                BoxShadow = new BoxShadowModel(0, 2, 4, 0, "#40000000", false),
                Children = [Node(ControlType.Button)]
            };

            var scroll = Node(ControlType.ScrollViewer) with
            {
                Children = [Node(ControlType.TextBlock)]
            };

            var innerCanvas = Node(ControlType.Canvas) with
            {
                Children = [Node(ControlType.Button)]
            };

            var stackVert = Node(ControlType.StackPanel) with
            {
                Orientation = AFG.Core.Enums.Orientation.Vertical,
                Children = [Node(ControlType.Button)]
            };

            var wrapHoriz = Node(ControlType.WrapPanel) with
            {
                Orientation = AFG.Core.Enums.Orientation.Horizontal,
                Children = [Node(ControlType.Button)]
            };

            var txtRight = Node(ControlType.TextBlock) with { Text = "R", HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Right };
            var tbRight = Node(ControlType.TextBox) with { Text = "R2", HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Right };

            var picLoaded = Node(ControlType.PictureBox) with { Source = pngPath, Stretch = CoreStretch.Fill, Background = "#101010" };
            var picLoadedUniform = Node(ControlType.Image) with { Source = pngPath, Stretch = CoreStretch.Uniform };
            var picLoadedUniformFill = Node(ControlType.Image) with { Source = pngPath, Stretch = CoreStretch.UniformToFill };
            var picLoadedNone = Node(ControlType.Image) with { Source = pngPath, Stretch = CoreStretch.None };
            var picInit = Node(ControlType.PictureBox) with { InitBitmap = true, BitmapBackgroundColor = "#ABCDEF" };
            var picInitInvalid = Node(ControlType.PictureBox) with { InitBitmap = true, BitmapBackgroundColor = "not-a-color" };
            var picBadBg = Node(ControlType.PictureBox) with { Background = "not-a-color" };
            var picBroken = Node(ControlType.PictureBox) with { Source = "C:\\definitely_missing_12345.png" };
            var picEmpty = Node(ControlType.PictureBox) with { Source = null, Text = null, Content = null };

            var media = Node(ControlType.MediaPlayer) with
            {
                Source = pngPath,
                AutoPlay = false,
                IsLooping = true,
                Volume = 0.5,
                Stretch = CoreStretch.Uniform
            };

            var dbg = Node(ControlType.DebugConsole) with { Text = "Logs" };
            var dbgNull = Node(ControlType.DebugConsole) with { Text = null };
            _ = FormRuntimePreviewBuilder.CreateRuntimeControl(dbgNull);
            var dbgRuntime = FormRuntimePreviewBuilder.CreateRuntimeControl(dbg) as Border;
            dbgRuntime.Should().NotBeNull();
            var clearBtn = ((dbgRuntime!.Child as Grid)!.Children[0] as DockPanel)!.Children.OfType<Button>().Single();
            clearBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            var fallback = new AstNode { Id = "fb1", Type = (ControlType)999 };

            var root = Node(ControlType.Canvas) with
            {
                Children = [grid, stack, stackVert, dock, wrap, wrapHoriz, txtRight, tbRight, borderBox, scroll, innerCanvas, picLoaded, picLoadedUniform, picLoadedUniformFill, picLoadedNone, picInit, picInitInvalid, picBadBg, picBroken, picEmpty, media, dbg, fallback]
            };

            var doc = FormDocument.CreateDefault("RuntimeDoc") with
            {
                CanvasWidth = 800,
                CanvasHeight = 600,
                BackgroundColor = "#445566",
                RootNode = root with { Width = null, Height = null }
            };

            var built = FormRuntimePreviewBuilder.BuildRuntimeControlTree(doc);
            built.Should().BeOfType<Canvas>();
            ((Canvas)built).Width.Should().Be(800);
            ((Canvas)built).Height.Should().Be(600);

            var builtExplicit = FormRuntimePreviewBuilder.BuildRuntimeControlTree(doc with { RootNode = root with { Width = 500, Height = 400 } });
            ((Canvas)builtExplicit).Width.Should().Be(500);
            ((Canvas)builtExplicit).Height.Should().Be(400);

            // Root containerFallback when root is non-visual
            var nonVisDoc = FormDocument.CreateDefault("NonVis") with { RootNode = Node(ControlType.DispatcherTimer) };
            FormRuntimePreviewBuilder.BuildRuntimeControlTree(nonVisDoc).Should().BeOfType<Canvas>();
        }
        finally
        {
            if (File.Exists(pngPath)) File.Delete(pngPath);
        }
    }

    [Fact]
    public async Task InspectorViewModels_ShouldCoverAllBindingEventAndParameterPaths()
    {
        // BindingItemViewModel
        var bVm = new BindingItemViewModel();
        bVm.TargetControlType = ControlType.Slider;
        bVm.TargetControlType = ControlType.Slider; // keep existing TargetProperty branch
        bVm.TargetProperty = "IsEnabled";
        bVm.ViewModelProperty = "SliderEnabled";
        bVm.ToDefinition().CustomDataType.Should().NotBeNullOrEmpty();

        bVm.CustomDataType = "   ";
        bVm.ToDefinition().CustomDataType.Should().BeNull();

        var bFrom = BindingItemViewModel.FromDefinition(new BindingDefinition("", "VmProp", CoreBindingMode.TwoWay, "double"), ControlType.Slider);
        bFrom.ViewModelProperty.Should().Be("VmProp");
        var bFromInvalid = BindingItemViewModel.FromDefinition(new BindingDefinition("Text", "VmProp", CoreBindingMode.OneWay, "InvalidType_XYZ"), ControlType.TextBox);
        bFromInvalid.CustomDataType.Should().Be("string");

        // EventParameterItemViewModel
        var pVm = new EventParameterItemViewModel { Name = "  ", Type = "  ", ValueOrPath = " " };
        var pDef = pVm.ToDefinition();
        pDef.Name.Should().Be("parameter");
        pDef.Type.Should().Be("object?");
        pDef.ValueOrPath.Should().BeNull();

        // EventItemViewModel
        var evVm = new EventItemViewModel();
        int paramChanges = 0;
        evVm.ParameterChanged += () => paramChanges++;
        evVm.AddParameterCommand.Execute(null);
        evVm.Parameters[0].Name = "customArg";
        evVm.EventName = "PointerPressed"; // non-default parameters branch (does not reset)
        evVm.Parameters.Clear();
        evVm.EventName = "Click"; // empty parameters branch -> resets defaults
        evVm.RemoveParameterCommand.Execute(evVm.Parameters[0]);
        evVm.ToDefinition().EventName.Should().Be("Click");

        var evFromEmpty = EventItemViewModel.FromDefinition(new EventMappingDefinition("Click", "DoCmd", IsAsync: true, Parameters: []), ControlType.Button);
        evFromEmpty.Parameters.Should().NotBeEmpty();
        var evForm = EventItemViewModel.FromFormEventDefinition(new EventMappingDefinition("Loaded", "OnLoaded", IsAsync: false, Parameters: [new EventParameterDefinition("arg1", "object?", null, false)]));
        evForm.Parameters.Should().HaveCount(1);
        var evFormEmpty = EventItemViewModel.FromFormEventDefinition(new EventMappingDefinition("Loaded", "OnLoaded", IsAsync: false, Parameters: []));
        evFormEmpty.Parameters.Should().NotBeEmpty();

        // FunctionParameterItemViewModel
        var fpVm = new FunctionParameterItemViewModel();
        int fpChanges = 0;
        fpVm.Changed += () => fpChanges++;
        fpVm.Name = "x";
        fpVm.Type = "int";
        fpVm.DefaultValue = "0";
        fpVm.Description = "desc";
        fpChanges.Should().Be(4);
        fpVm.Name = " ";
        fpVm.Type = " ";
        fpVm.DefaultValue = " ";
        fpVm.Description = " ";
        var fpDef = fpVm.ToDefinition();
        fpDef.Name.Should().Be("param");
        fpDef.Type.Should().Be("string");
        fpDef.DefaultValue.Should().BeNull();

        // InspectorViewModel with FakeFileDialogService
        var fakeDlg = new FakeFileDialogService { ImagePath = @"C:\temp\icon.png", MediaPath = @"C:\temp\clip.mp4" };
        var insp = new InspectorViewModel(fakeDlg);
        insp.SelectForm();
        insp.AddEventCommand.Execute(null); // IsFormSelected == true -> forwards to AddFormEvent
        insp.BrowseFormIconCommand.CanExecute(null).Should().BeTrue();
        await insp.BrowseFormIconCommand.ExecuteAsync(null); // _currentDocument null yet? Check FormIcon updates

        var doc = FormDocument.CreateDefault("InspForm") with
        {
            Events = [new EventMappingDefinition("Loaded", "LoadedCmd")]
        };
        insp.LoadDocument(null);
        insp.LoadDocument(doc);
        await insp.BrowseFormIconCommand.ExecuteAsync(null);
        insp.FormIcon.Should().Contain("icon.png");
        insp.SetFormBackgroundColorCommand.Execute("#123456");
        insp.SetFormBackgroundColorCommand.Execute("");
        insp.ApplyFormPresetCommand.Execute("1024x768");
        insp.ApplyFormPresetCommand.Execute("invalid");

        // Trigger all form property partials & architecture toggle
        FormDocument? lastUpdatedForm = null;
        insp.FormUpdated += d => lastUpdatedForm = d;
        insp.FormTitle = "Updated Title";
        insp.FormMinWidth = 100;
        insp.FormMinHeight = 100;
        insp.FormMaxWidth = 1600;
        insp.FormMaxHeight = 1200;
        insp.FormWindowStartupLocation = AFG.Core.Enums.WindowStartupLocation.CenterOwner;
        insp.FormWindowState = AFG.Core.Enums.WindowState.Maximized;
        insp.FormCanResize = false;
        insp.FormTopmost = true;
        insp.FormShowInTaskbar = false;
        insp.FormSystemDecorations = AFG.Core.Enums.SystemDecorations.BorderOnly;
        insp.FormViewClassName = "CustomView";
        insp.FormViewModelClassName = "CustomVm";
        insp.FormRootNamespace = "Demo.App";
        insp.FormTargetLanguage = TargetLanguage.VisualBasic;
        insp.FormArchitectureMode = ArchitectureMode.PureMvvm;
        insp.FormGenerateCodeBehindFields.Should().BeFalse();
        insp.FormGenerateCodeBehindFields = true;
        insp.FormArchitectureMode.Should().Be(ArchitectureMode.Hybrid);
        insp.FormGenerateCodeBehindFields = false;
        insp.FormArchitectureMode.Should().Be(ArchitectureMode.PureMvvm);
        insp.AddFormEventCommand.Execute(null);
        insp.FormEvents[0].CommandProperty = "ChangedCmd";
        insp.FormEvents[0].Parameters[0].Name = "p1";
        insp.RemoveFormEventCommand.Execute(insp.FormEvents[0]);
        lastUpdatedForm.Should().NotBeNull();

        // Load LogicFunction node & mutate parameters
        var logicNode = Node(ControlType.LogicFunction) with
        {
            Name = "CalcSvc",
            LogicFunction = new LogicFunctionDefinition
            {
                Name = "Compute",
                ReturnType = "int",
                Parameters = [new FunctionParameter { Name = "a", Type = "int", DefaultValue = "1", Description = "A" }]
            },
            Bindings = [new BindingDefinition("Text", "Val")],
            Events = [new EventMappingDefinition("Click", "ClickCmd")]
        };
        insp.LoadNode(logicNode, doc.RootNode);
        insp.AddLogicParameterCommand.Execute(null);
        insp.LogicParameters[0].Name = "b";
        insp.LogicServiceName = "CalcSvc2";
        insp.LogicFunctionName = "Compute2";
        insp.LogicNamespace = "MyNs";
        insp.LogicLanguage = TargetLanguage.FSharp;
        insp.LogicOutputPath = "Logic";
        insp.LogicReturnType = "double";
        insp.LogicIsAsync = true;
        insp.LogicDescription = "Calculates";
        insp.LogicCustomImplementation = "return 1.0;";
        insp.RemoveLogicParameterCommand.Execute(insp.LogicParameters[0]);

        // Load PictureBox / MediaPlayer / Button & mutate all node properties
        var picNode = Node(ControlType.PictureBox) with
        {
            BoxShadow = new BoxShadowModel(1, 2, 3, 4, "#40000000", true),
            BorderThickness = ThicknessModel.Uniform(1),
            CornerRadius = CornerRadiusModel.Uniform(2)
        };
        insp.LoadNode(picNode, new AstNode { Id = "g1", Type = ControlType.Grid });
        await insp.BrowseImageCommand.ExecuteAsync(null);
        insp.Source.Should().Contain("icon.png");
        insp.Source = "https://example.com/a.png";
        insp.ImageFileInfo.Should().Contain("URL");
        await insp.BrowseMediaCommand.ExecuteAsync(null);
        insp.Source.Should().Contain("clip.mp4");

        // All visual node partials
        insp.NodeName = "Pic1";
        insp.Text = "T";
        insp.Content = "C";
        insp.Header = "H";
        insp.Watermark = "W";
        insp.Stretch = CoreStretch.Fill;
        insp.UseRelativePath = false;
        insp.InitBitmap = true;
        insp.BitmapBackgroundColor = "#112233";
        insp.Width = 220;
        insp.Height = 140;
        insp.AutoSize = true;
        insp.CanvasLeft = 10;
        insp.CanvasTop = 20;
        insp.GridRow = 1;
        insp.GridColumn = 2;
        insp.GridRowSpan = 2;
        insp.GridColumnSpan = 2;
        insp.MarginLeft = 1;
        insp.MarginTop = 2;
        insp.MarginRight = 3;
        insp.MarginBottom = 4;
        insp.HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Center;
        insp.VerticalAlignment = AFG.Core.Enums.VerticalAlignment.Bottom;
        insp.Opacity = 0.8;
        insp.IsEnabled = false;
        insp.IsVisible = false;
        insp.FontSize = 16;
        insp.Background = "#FFFFFF";
        insp.Foreground = "#000000";
        insp.BorderBrush = "#888888";
        insp.BorderThicknessLeft = 2;
        insp.BorderThicknessTop = 2;
        insp.BorderThicknessRight = 2;
        insp.BorderThicknessBottom = 2;
        insp.CornerRadiusTopLeft = 4;
        insp.CornerRadiusTopRight = 4;
        insp.CornerRadiusBottomRight = 4;
        insp.CornerRadiusBottomLeft = 4;
        insp.HasBoxShadow = true;
        insp.BoxShadowOffsetX = 1;
        insp.BoxShadowOffsetY = 2;
        insp.BoxShadowBlur = 5;
        insp.BoxShadowSpread = 1;
        insp.BoxShadowColor = "#80000000";
        insp.BoxShadowInset = false;

        var mediaNode = Node(ControlType.MediaPlayer);
        insp.LoadNode(mediaNode, new AstNode { Id = "d1", Type = ControlType.DockPanel });
        insp.AutoPlay = true;
        insp.IsLooping = true;
        insp.Volume = 0.7;

        var tmrNode = Node(ControlType.DispatcherTimer);
        insp.LoadNode(tmrNode);
        insp.Interval = 250;

        var chkNode = Node(ControlType.CheckBox);
        insp.LoadNode(chkNode);
        insp.IsChecked = true;
        insp.AddBindingCommand.Execute(null);
        insp.Bindings[0].ViewModelProperty = "IsActive";
        insp.RemoveBindingCommand.Execute(insp.Bindings[0]);

        var sldNode = Node(ControlType.Slider);
        insp.LoadNode(sldNode);
        insp.Value = 42;
        insp.AddEventCommand.Execute(null);
        insp.Events[0].CommandProperty = "ChangedCmd";
        insp.Events[0].AddParameterCommand.Execute(null);
        insp.RemoveEventCommand.Execute(insp.Events[0]);
        insp.GetAvailablePropertiesForCurrentControl().Should().NotBeEmpty();

        // Additional edge branches for InspectorViewModel & InspectorViewModels
        insp.AddBindingCommand.Execute(null); // Button Default mode vs CheckBox TwoWay covered above
        insp.AddFormEventCommand.Execute(null);
        insp.RemoveEventCommand.Execute(insp.FormEvents[0]); // RemoveEvent removing a FormEvent fallback branch
        insp.RemoveEventCommand.Execute(new EventItemViewModel()); // Remove non-existent item

        insp.LoadNode(Node(ControlType.LogicFunction) with { Name = "", Text = "" });
        insp.LogicServiceName = " ";
        insp.LogicFunctionName = " ";
        insp.LogicReturnType = " ";
        insp.LogicDescription = " ";
        insp.LogicCustomImplementation = "";

        insp.LoadNode(Node(ControlType.TextBox));
        insp.AddBindingCommand.Execute(null); // TextBox -> TwoWay branch
        insp.LoadNode(Node(ControlType.CheckBox));
        insp.AddBindingCommand.Execute(null); // CheckBox -> TwoWay branch
        insp.LoadNode(Node(ControlType.Button));
        insp.HasBoxShadow = false;
        insp.Width = null;
        insp.Height = null;
        insp.FontSize = null;
        insp.Background = " ";
        insp.Foreground = " ";
        insp.BorderBrush = " ";
        insp.BorderThicknessLeft = 0;
        insp.BorderThicknessTop = 0;
        insp.BorderThicknessRight = 0;
        insp.BorderThicknessBottom = 0;
        insp.CornerRadiusTopLeft = 0;
        insp.CornerRadiusTopRight = 0;
        insp.CornerRadiusBottomRight = 0;
        insp.CornerRadiusBottomLeft = 0;
        insp.AddBindingCommand.Execute(null);

        insp.LoadNode(null);
        insp.GetAvailablePropertiesForCurrentControl().Should().Contain("Text");
        insp.AddBindingCommand.Execute(null); // null _currentNode early return
        insp.AddEventCommand.Execute(null); // null _currentNode + IsFormSelected

        var evNonEmpty = EventItemViewModel.FromDefinition(
            new EventMappingDefinition("Click", "Go", Parameters: [new EventParameterDefinition("e", "RoutedEventArgs", null, false)]),
            ControlType.Button);
        evNonEmpty.Parameters.Should().HaveCount(1);
        var fpNull = FunctionParameterItemViewModel.FromDefinition(new FunctionParameter { Name = "n", Type = "int", DefaultValue = null, Description = null });
        fpNull.DefaultValue.Should().BeEmpty();

        // UpdateImagePreviewInfo with an actual existing temp file
        var tmpImg = Path.GetTempFileName();
        try
        {
            insp.LoadNode(Node(ControlType.PictureBox) with { Source = tmpImg });
            insp.ImageFileInfo.Should().Contain("KB");
        }
        finally
        {
            if (File.Exists(tmpImg)) File.Delete(tmpImg);
        }

        // Null file dialog service & _currentDocument == null LogicFunction/URL/Validation/Reentrant edge branches
        var inspNoDlg = new InspectorViewModel();
        inspNoDlg.LoadDocument(doc with { ViewClassName = "", ViewModelClassName = "", RootNamespace = "", Icon = "" });
        inspNoDlg.LoadNode(Node(ControlType.LogicFunction));
        inspNoDlg.LoadNode(Node(ControlType.Grid));
        inspNoDlg.AddEventCommand.Execute(null); // Control with GetDefaultEvent == null
        inspNoDlg.LoadNode(Node(ControlType.Slider));
        inspNoDlg.LoadNode(Node(ControlType.Button) with { Name = "" }); // validation error -> ValidationErrors.Add loop
        inspNoDlg.LoadNode(Node(ControlType.Image) with { InitBitmap = true, BitmapBackgroundColor = null });
        inspNoDlg.LoadNode(Node(ControlType.PictureBox) with { Source = "http://example.com/img.png" });
        inspNoDlg.LoadNode(Node(ControlType.DispatcherTimer));
        inspNoDlg.Interval = null;
        inspNoDlg.LoadNode(Node(ControlType.MediaPlayer));
        inspNoDlg.AutoPlay = null;
        inspNoDlg.Volume = null;
        await inspNoDlg.BrowseFormIconCommand.ExecuteAsync(null);
        await inspNoDlg.BrowseImageCommand.ExecuteAsync(null);
        await inspNoDlg.BrowseMediaCommand.ExecuteAsync(null);

        // Whitespace / null inspector property branches & re-entrant LoadNode during PropertyChanged
        insp.FormBackgroundColor = "   ";
        insp.BoxShadowColor = "   ";
        insp.BitmapBackgroundColor = "   ";
        insp.LogicOutputPath = "   ";
        insp.LogicNamespace = "   ";
        insp.FormMinWidth = null;
        insp.FormMaxWidth = null;

        // Null _currentDocument specifically for LogicFunction fallback + reentrant LoadNode while _isUpdating
        var inspBare = new InspectorViewModel();
        bool triggeredReentrant = false;
        inspBare.PropertyChanged += (_, _) =>
        {
            if (!triggeredReentrant)
            {
                triggeredReentrant = true;
                inspBare.LoadNode(Node(ControlType.Button));
            }
        };
        inspBare.LoadNode(Node(ControlType.LogicFunction) with { OutputPath = null, TargetNamespace = null, TargetLanguage = null, LogicFunction = null });
        inspBare.NodeUpdated += _ => inspBare.LoadNode(Node(ControlType.Button));
        inspBare.Text = "TriggerReentrant";
    }

    [Fact]
    public async Task CanvasViewModel_And_MainViewModel_ShouldCoverAllCommandsAndWorkflows()
    {
        var canvas = new CanvasViewModel();
        int canvasDocEvents = 0, canvasSelEvents = 0;
        canvas.DocumentChanged += _ => canvasDocEvents++;
        canvas.SelectionChanged += _ => canvasSelEvents++;
        Action nullLoad = () => canvas.LoadDocument(null!);
        nullLoad.Should().Throw<ArgumentNullException>();
        Action nullUpdateForm = () => canvas.UpdateFormProperties(null!);
        nullUpdateForm.Should().Throw<ArgumentNullException>();
        Action nullAdd = () => canvas.AddControlFromToolbox(null!);
        nullAdd.Should().Throw<ArgumentNullException>();
        Action nullUpdateNode = () => canvas.UpdateNodeProperties(null!);
        nullUpdateNode.Should().Throw<ArgumentNullException>();

        // Presets & canvas size
        canvas.ApplyPreset(null);
        canvas.ApplyPreset(CanvasPreset.Custom);
        var preset720 = CanvasPreset.Presets.First(p => p.Width == 1280);
        canvas.ApplyPreset(preset720);
        canvas.CanvasWidth.Should().Be(1280);
        canvas.SetCanvasSize(null);
        canvas.SetCanvasSize("invalid");
        canvas.SetCanvasSize("900x500");
        canvas.CanvasWidth.Should().Be(900);
        canvas.UseCompiledBindings = true;
        canvas.UseCompiledBindings.Should().BeTrue();
        canvas.EnableDependencyInjection = true;
        canvas.EnableDependencyInjection.Should().BeTrue();

        // Add containers & children
        var tbItems = ToolboxService.GetAvailableItems();
        var gridItem = tbItems.First(i => i.Type == ControlType.Grid);
        var btnItem = tbItems.First(i => i.Type == ControlType.Button);
        var txtItem = tbItems.First(i => i.Type == ControlType.TextBox);
        var picItem = tbItems.First(i => i.Type == ControlType.PictureBox);
        var tmrItem = tbItems.First(i => i.Type == ControlType.DispatcherTimer);

        canvas.AddControlFromToolbox(gridItem, 50, 50);
        var gridId = canvas.SelectedNode!.Id;
        canvas.AddControlFromToolbox(btnItem, 60, 60, gridId);
        var btn1Id = canvas.SelectedNode!.Id;
        canvas.AddControlFromToolbox(txtItem, 100, 100);
        var txtId = canvas.SelectedNode!.Id;
        canvas.AddControlFromToolbox(picItem, 200, 200);
        var picId = canvas.SelectedNode!.Id;
        canvas.AddControlFromToolbox(tmrItem);

        // FindInnermostContainerAt + Move/Resize/Reorder
        CanvasViewModel.FindInnermostContainerAt(canvas.Document.RootNode, 70, 70).Should().NotBeNull();
        canvas.ReorderChild(gridId, btn1Id, 0);
        canvas.MoveNode(btn1Id, 80, 80);
        canvas.MoveNode("missing", 0, 0);
        canvas.ResizeNode(txtId, 200, 40, 110, 120);
        canvas.SnapToGrid = false;
        canvas.ResizeNode(txtId, 185, 33, null, null);
        canvas.ResizeNode(txtId, 185, 33, 111, 121);
        canvas.SnapToGrid = true;
        canvas.ResizeNode("missing", 10, 10);

        // Selection, toggle, multi-select, all 6 align, distribute, nudge, copy, paste, undo, redo, delete
        canvas.SelectNode(null);
        canvas.SelectNode(btn1Id);
        canvas.SelectNode(txtId, isToggle: true);
        canvas.SelectedNodeIds.Should().Contain([btn1Id, txtId]);
        canvas.SelectNode(txtId, isToggle: true); // untoggle
        canvas.SelectNodes([btn1Id, txtId, picId, canvas.Document.RootNode.Id]);
        foreach (NodeAlignmentType align in Enum.GetValues<NodeAlignmentType>())
        {
            canvas.AlignSelectedNodes(align);
        }
        canvas.DistributeSelectedNodes(horizontal: true);
        canvas.DistributeSelectedNodes(horizontal: false);
        canvas.NudgeSelectedNodes(4, 4);
        canvas.CopySelectedNodes();
        canvas.PasteNodes();
        canvas.UpdateNodeProperties(AstTreeOperations.FindNodeById(canvas.Document.RootNode, txtId)! with { Text = "Edited" });
        canvas.Undo();
        canvas.Redo();
        canvas.DeleteSelectedNodes();

        // Select container -> AddControlFromToolbox nests into SelectedNode.IsContainer; MoveNode onto sibling triggers GuideLines
        canvas.SelectNode(gridId);
        canvas.AddControlFromToolbox(btnItem);
        canvas.SelectNode(picId);
        canvas.MoveNode(picId, 240, 200);
        canvas.AddControlFromToolbox(txtItem, 240, 200);
        canvas.MoveNode(picId, 241, 201); // aligns to txtItem -> GuideLines non-empty

        // Root-level siblings for SnappingEngine ActiveGuideLines + unsubscribed ReorderChild/PasteNodes
        canvas.SelectNode(canvas.Document.RootNode.Id);
        canvas.AddControlFromToolbox(btnItem, 550, 100);
        var guideBtn1Id = canvas.Document.RootNode.Children.Last().Id;
        canvas.SelectNode(canvas.Document.RootNode.Id);
        canvas.AddControlFromToolbox(btnItem, 550, 200);
        canvas.MoveNode(guideBtn1Id, 551, 200);

        // Exercise CanvasViewModel mutations with NO subscribers (false branches of ?.Invoke)
        var unsubCanvas = new CanvasViewModel();
        unsubCanvas.UpdateFormProperties(unsubCanvas.Document); // identical doc no-op
        unsubCanvas.AddControlFromToolbox(btnItem, 10, 10);
        unsubCanvas.AddControlFromToolbox(btnItem, 60, 10);
        unsubCanvas.AddControlFromToolbox(btnItem, 110, 10);
        var uIds = unsubCanvas.Document.RootNode.Children.Select(c => c.Id).ToArray();
        unsubCanvas.MoveNode(uIds[0], 20, 20);
        unsubCanvas.ResizeNode(uIds[0], 80, 30);
        unsubCanvas.ReorderChild(unsubCanvas.Document.RootNode.Id, uIds[0], 1);
        unsubCanvas.SelectNodes(["", "nonexistent", uIds[0], uIds[1], uIds[2]]);
        unsubCanvas.CopySelectedNodes();
        unsubCanvas.PasteNodes();
        unsubCanvas.NudgeSelectedNodes(2, 2);
        unsubCanvas.AlignSelectedNodes(NodeAlignmentType.AlignLeft);
        unsubCanvas.DistributeSelectedNodes(true);
        unsubCanvas.UpdateNodeProperties(unsubCanvas.Document.RootNode.Children[0] with { Text = "U" });
        unsubCanvas.SelectNodes([uIds[0], unsubCanvas.Document.RootNode.Id]);
        unsubCanvas.DeleteSelectedNodes();
        unsubCanvas.Undo();
        unsubCanvas.Redo();
        unsubCanvas.LoadDocument(FormDocument.CreateDefault("Fresh"));
        new ToolboxViewModel().TriggerDoubleClick(btnItem);

        // MainViewModel with fake services
        var tempDir = Path.Combine(Path.GetTempPath(), $"afg_mvm_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var afgFile = Path.Combine(tempDir, "saved.afg.json");
        var exportDir = Path.Combine(tempDir, "exported");
        try
        {
            var dlg = new FakeFileDialogService
            {
                OpenPath = afgFile,
                SavePath = afgFile,
                FolderPath = exportDir
            };
            var clip = new FakeClipboardService();
            var notif = new FakeNotificationService();
            var prev = new FakePreviewWindowService();

            var mainVm = new MainViewModel(dlg, clip, notif, prev);
            mainVm.ToggleLeftPanelCommand.Execute(null);
            mainVm.ToggleRightPanelCommand.Execute(null);
            mainVm.ToggleCodePanelCommand.Execute(null);

            mainVm.OpenCustomResolutionDialogCommand.Execute(null);
            mainVm.CustomResolutionWidth = 1024;
            mainVm.CustomResolutionHeight = 768;
            mainVm.ApplyCustomResolutionCommand.Execute(null);
            mainVm.CloseCustomResolutionDialogCommand.Execute(null);

            mainVm.OpenProjectNameDialogCommand.Execute(null);
            mainVm.CustomProjectNameInput = "MyAppName";
            mainVm.ApplyProjectNameCommand.Execute(null);
            mainVm.CloseProjectNameDialogCommand.Execute(null);

            mainVm.Toolbox.SelectedItem = btnItem;
            mainVm.AddSelectedToolboxItemCommand.Execute(null);
            mainVm.Toolbox.StartDrag(btnItem);
            mainVm.Toolbox.EndDrag();
            mainVm.Toolbox.TriggerDoubleClick(txtItem);
            mainVm.Toolbox.SearchText = "Button";
            mainVm.Toolbox.SearchText = "";

            var addedId = mainVm.Canvas.Document.RootNode.Children.FirstOrDefault()?.Id;
            addedId.Should().NotBeNullOrEmpty();
            mainVm.Canvas.SelectNode(addedId);
            mainVm.VisualTree.SyncSelection(addedId);

            // Live code & form preview sync
            mainVm.OpenCodePreview();
            mainVm.OpenFormPreview();
            mainVm.Inspector.Text = "TriggerSync";
            mainVm.Inspector.FormTitle = "SyncTitle";

            await mainVm.CopyViewCodeCommand.ExecuteAsync(null);
            await mainVm.CopyVmCodeCommand.ExecuteAsync(null);
            clip.LastText.Should().NotBeNullOrEmpty();

            // Multi-language & architecture generation coverage
            foreach (TargetLanguage lang in Enum.GetValues<TargetLanguage>())
            {
                foreach (ArchitectureMode arch in Enum.GetValues<ArchitectureMode>())
                {
                    mainVm.Canvas.UpdateFormProperties(mainVm.Canvas.Document with
                    {
                        TargetLanguage = lang,
                        ArchitectureMode = arch
                    });
                    mainVm.GeneratedViewCode.Should().NotBeNullOrEmpty();
                }
            }

            // Commands forwarding to Canvas
            mainVm.UndoCommand.Execute(null);
            mainVm.RedoCommand.Execute(null);
            mainVm.CopyNodesCommand.Execute(null);
            mainVm.PasteNodesCommand.Execute(null);
            mainVm.AlignLeftCommand.Execute(null);
            mainVm.AlignCenterCommand.Execute(null);
            mainVm.AlignRightCommand.Execute(null);
            mainVm.AlignTopCommand.Execute(null);
            mainVm.AlignMiddleCommand.Execute(null);
            mainVm.AlignBottomCommand.Execute(null);
            mainVm.DistributeHorizontalCommand.Execute(null);
            mainVm.DistributeVerticalCommand.Execute(null);
            mainVm.DeleteSelectedNodeCommand.Execute(null);

            // Save, Open, Export, New
            await mainVm.SaveDocumentCommand.ExecuteAsync(null);
            File.Exists(afgFile).Should().BeTrue();
            await mainVm.OpenDocumentCommand.ExecuteAsync(null);
            await mainVm.ExportFullProjectCommand.ExecuteAsync(null);
            Directory.Exists(exportDir).Should().BeTrue();

            // Cancelled dialogs & error paths
            dlg.OpenPath = null;
            dlg.SavePath = null;
            dlg.FolderPath = null;
            await mainVm.OpenDocumentCommand.ExecuteAsync(null);
            await mainVm.SaveDocumentCommand.ExecuteAsync(null);
            await mainVm.ExportFullProjectCommand.ExecuteAsync(null);

            // Error paths (JsonException, IOException on save/export)
            var badJsonPath = Path.Combine(tempDir, "bad.afg.json");
            File.WriteAllText(badJsonPath, "{ invalid json");
            dlg.OpenPath = badJsonPath;
            await mainVm.OpenDocumentCommand.ExecuteAsync(null);

            var lockedPath = Path.Combine(tempDir, "locked.afg.json");
            File.WriteAllText(lockedPath, "{}");
            using (var lockStream = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                dlg.OpenPath = lockedPath;
                await mainVm.OpenDocumentCommand.ExecuteAsync(null);
            }

            dlg.SavePath = tempDir; // directory path triggers UnauthorizedAccessException / IOException on File.WriteAllTextAsync
            await mainVm.SaveDocumentCommand.ExecuteAsync(null);

            dlg.FolderPath = afgFile; // existing file path triggers IOException on Export
            await mainVm.ExportFullProjectCommand.ExecuteAsync(null);
            notif.Notifications.Count(n => n.IsError).Should().BeGreaterThanOrEqualTo(4);

            mainVm.NewDocumentCommand.Execute(null);

            // LogicFunction live preview generation for all 4 TargetLanguages
            foreach (TargetLanguage lang in new[] { TargetLanguage.CSharp, TargetLanguage.FSharp, TargetLanguage.VisualBasic, TargetLanguage.Cpp })
            {
                var fnNode = Node(ControlType.LogicFunction) with
                {
                    Name = $"Svc_{lang}",
                    TargetLanguage = lang,
                    LogicFunction = new LogicFunctionDefinition { Name = "Run", ReturnType = "void" }
                };
                mainVm.Canvas.LoadDocument(FormDocument.CreateDefault($"Form_{lang}") with
                {
                    TargetLanguage = lang,
                    RootNode = Node(ControlType.Canvas) with { Children = [fnNode] }
                });
                mainVm.Canvas.SelectNode(fnNode.Id);
                mainVm.GeneratePreviewCode();
                mainVm.GeneratedViewCode.Should().NotBeNullOrEmpty();
            }

            // Trigger RootNode selection + GeneratePreviewCode catch via unsupported TargetLanguage
            mainVm.Canvas.SelectNode(mainVm.Canvas.Document.RootNode.Id);
            mainVm.Canvas.UpdateFormProperties(mainVm.Canvas.Document with { TargetLanguage = (TargetLanguage)999 });
            mainVm.GeneratePreviewCode();

            // MainViewModel with dlg + clip BUT NotificationService == null & PreviewService == null (covers _notificationService?.Show false!)
            var noNotifVm = new MainViewModel(dlg, clip, null, null);
            noNotifVm.NewDocumentCommand.Execute(null);
            dlg.SavePath = afgFile;
            await noNotifVm.SaveDocumentCommand.ExecuteAsync(null);
            dlg.OpenPath = afgFile;
            await noNotifVm.OpenDocumentCommand.ExecuteAsync(null);
            dlg.OpenPath = badJsonPath;
            await noNotifVm.OpenDocumentCommand.ExecuteAsync(null);
            dlg.OpenPath = lockedPath;
            using (var ls2 = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                await noNotifVm.OpenDocumentCommand.ExecuteAsync(null);
            }
            dlg.SavePath = tempDir;
            await noNotifVm.SaveDocumentCommand.ExecuteAsync(null);
            dlg.FolderPath = afgFile;
            await noNotifVm.ExportFullProjectCommand.ExecuteAsync(null);
            dlg.FolderPath = Path.Combine(tempDir, "exported2");
            await noNotifVm.ExportFullProjectCommand.ExecuteAsync(null);
            await noNotifVm.CopyViewCodeCommand.ExecuteAsync(null);
            await noNotifVm.CopyVmCodeCommand.ExecuteAsync(null);
            foreach (TargetLanguage l in new[] { TargetLanguage.CSharp, TargetLanguage.FSharp, TargetLanguage.VisualBasic })
            {
                noNotifVm.Canvas.UpdateFormProperties(noNotifVm.Canvas.Document with { TargetLanguage = l, ArchitectureMode = ArchitectureMode.Hybrid });
                noNotifVm.GeneratePreviewCode();
                noNotifVm.Canvas.UpdateFormProperties(noNotifVm.Canvas.Document with { TargetLanguage = l, ArchitectureMode = ArchitectureMode.CodeBehind });
                noNotifVm.GeneratePreviewCode();
            }
            var badLogicNode = Node(ControlType.LogicFunction) with { TargetLanguage = (TargetLanguage)999, LogicFunction = new LogicFunctionDefinition { Name = "Bad" } };
            noNotifVm.Canvas.LoadDocument(FormDocument.CreateDefault("BadLogic") with { RootNode = Node(ControlType.Canvas) with { Children = [badLogicNode] } });
            noNotifVm.Canvas.SelectNode(badLogicNode.Id);
            noNotifVm.GeneratePreviewCode();

            // Default MainViewModel with null services & empty Canvas/Inspector edge branches
            var bareMain = new MainViewModel();
            bareMain.NewDocumentCommand.Execute(null);
            await bareMain.OpenDocumentCommand.ExecuteAsync(null);
            await bareMain.SaveDocumentCommand.ExecuteAsync(null);
            await bareMain.ExportFullProjectCommand.ExecuteAsync(null);
            await bareMain.CopyViewCodeCommand.ExecuteAsync(null);
            await bareMain.CopyVmCodeCommand.ExecuteAsync(null);
            bareMain.OpenCodePreview();
            bareMain.OpenFormPreview();
            bareMain.Inspector.FormTitle = "  ";
            bareMain.Inspector.FormViewClassName = "  ";
            bareMain.Inspector.FormViewModelClassName = "  ";
            bareMain.Inspector.FormRootNamespace = "  ";
            bareMain.Canvas.UseCompiledBindings = false;
            bareMain.Canvas.EnableDependencyInjection = false;
            bareMain.Canvas.DeleteSelectedNode();
            bareMain.Canvas.CopySelectedNodes();
            bareMain.Canvas.PasteNodes();
            bareMain.Canvas.SelectNodes([]);
            bareMain.Canvas.AlignSelectedNodes(NodeAlignmentType.AlignLeft);
            bareMain.Canvas.DistributeSelectedNodes(true);
            bareMain.Canvas.NudgeSelectedNodes(1, 1);
            bareMain.Toolbox.TriggerDoubleClick(btnItem);
            bareMain.Toolbox.StartDrag(btnItem);
            bareMain.Toolbox.EndDrag();
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }
}
