using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Models.Logic;
using AFG.Generators.CSharpMarkup;
using AFG.Generators.FSharp;
using AFG.Generators.Mvvm;
using AFG.Generators.ProjectExport;
using AFG.Generators.VisualBasic;
using FluentAssertions;

namespace AFG.Generators.Tests;

public class AllLanguagesMatrixCoverageTests
{
    private static FormDocument CreateMegaDocument(
        TargetLanguage language,
        ArchitectureMode archMode,
        bool compiledBindings = true,
        bool includeDebugConsole = true,
        bool includeNonVisual = true,
        bool includeServices = true)
    {
        var allTypesAndProps = new (string Target, ControlType Ctrl, string VmProp, string CustomType, BindingMode Mode)[]
        {
            ("Text", ControlType.TextBlock, "TitleText", "string", BindingMode.OneWay),
            ("Content", ControlType.Button, "BtnContent", "string?", BindingMode.OneTime),
            ("IsChecked", ControlType.CheckBox, "FlagBool", "bool", BindingMode.TwoWay),
            ("IsChecked", ControlType.CheckBox, "FlagNullableBool", "bool?", BindingMode.TwoWay),
            ("SelectedIndex", ControlType.ComboBox, "SelIdx", "int", BindingMode.TwoWay),
            ("SelectedIndex", ControlType.ComboBox, "SelIdxNull", "int?", BindingMode.Default),
            ("Interval", ControlType.DispatcherTimer, "LongTick", "long", BindingMode.OneWay),
            ("Value", ControlType.Slider, "ValDouble", "double", BindingMode.TwoWay),
            ("Value", ControlType.Slider, "ValDoubleNull", "double?", BindingMode.Default),
            ("FontSize", ControlType.TextBlock, "FontFloat", "float", BindingMode.OneWay),
            ("Opacity", ControlType.Button, "OpFloatNull", "float?", BindingMode.OneWay),
            ("Value", ControlType.ProgressBar, "ValDec", "decimal", BindingMode.OneWay),
            ("Value", ControlType.ProgressBar, "ValDecNull", "decimal?", BindingMode.OneWay),
            ("SelectedItem", ControlType.ListBox, "SelObj", "object", BindingMode.TwoWay),
            ("Position", ControlType.MediaPlayer, "PosSpan", "TimeSpan", BindingMode.OneWay),
            ("Duration", ControlType.MediaPlayer, "DurSpanNull", "TimeSpan?", BindingMode.OneWay),
            ("SelectedDate", ControlType.DatePicker, "SelDateOffNull", "DateTimeOffset?", BindingMode.TwoWay),
            ("SelectedDate", ControlType.DatePicker, "SelDateOff", "DateTimeOffset", BindingMode.TwoWay),
            ("SelectedDate", ControlType.DatePicker, "SelDate", "DateTime", BindingMode.TwoWay),
            ("State", ControlType.MediaPlayer, "PlayerState", "MediaState", BindingMode.OneWay),
            ("Stretch", ControlType.PictureBox, "ImgStretch", "Avalonia.Media.Stretch", BindingMode.OneWay),
            ("Source", ControlType.PictureBox, "PicImg", "Avalonia.Media.IImage?", BindingMode.OneWay),
            ("CurrentFrame", ControlType.MediaPlayer, "FrameBmp", "Avalonia.Media.Imaging.Bitmap?", BindingMode.OneWay),
            ("Source", ControlType.Image, "WritablePic", "Avalonia.Media.Imaging.WriteableBitmap?", BindingMode.OneWay),
            ("ItemsSource", ControlType.ComboBox, "StrItems", "ObservableCollection<string>", BindingMode.OneWay),
            ("ItemsSource", ControlType.ListBox, "ObjItems", "ObservableCollection<object>", BindingMode.OneWay),
            ("LogEntries", ControlType.DebugConsole, "CustomLogs", "ObservableCollection<LogEntry>", BindingMode.OneWay),
            ("SelectedItem", ControlType.ComboBox, "CustomDtoProp", "MyApp.CustomDto?", BindingMode.TwoWay),
        };

        var bindingNodes = allTypesAndProps.Select((x, i) => new AstNode
        {
            Id = $"bnd_{i}",
            Name = i % 2 == 0 ? "DupName" : $"Ctrl_{i}",
            Type = x.Ctrl,
            Width = 120,
            Height = 32,
            CanvasLeft = 10 + i * 2,
            CanvasTop = 20,
            Text = x.Target == "Text" ? "Quote \"Hello\" \\ Path" : null,
            Content = x.Target == "Content" ? "Press \"OK\"" : null,
            IsChecked = x.Target == "IsChecked" ? true : null,
            Value = x.Target == "Value" ? 42.5 : null,
            Volume = x.Ctrl == ControlType.MediaPlayer ? 0.75 : null,
            Position = x.Ctrl == ControlType.MediaPlayer ? 12.5 : null,
            AutoPlay = x.Ctrl == ControlType.MediaPlayer ? true : null,
            IsLooping = x.Ctrl == ControlType.MediaPlayer ? true : null,
            Source = x.Ctrl == ControlType.MediaPlayer ? "Assets/clip.mp4" : null,
            Bindings = [new BindingDefinition(x.Target, x.VmProp, x.Mode, CustomDataType: x.CustomType)]
        }).ToImmutableList();

        var gridChild1 = new AstNode
        {
            Id = "g_btn", Name = "GridBtn", Type = ControlType.Button, GridRow = 1, GridColumn = 1, GridRowSpan = 2, GridColumnSpan = 2,
            Content = "Save", FontWeight = "Bold", FontSize = 14, Background = "#223344", Foreground = "#FFFFFF", BorderBrush = "#556677",
            BorderThickness = new ThicknessModel(1, 2, 1, 2), CornerRadius = new CornerRadiusModel(4, 4, 4, 4),
            Padding = new ThicknessModel(6, 4, 6, 4), Margin = new ThicknessModel(2, 2, 2, 2),
            HorizontalAlignment = AFG.Core.Enums.HorizontalAlignment.Center, VerticalAlignment = AFG.Core.Enums.VerticalAlignment.Bottom,
            Opacity = 0.85, IsEnabled = false, IsVisible = false, ZIndex = 3, MinWidth = 50, MinHeight = 20, MaxWidth = 300, MaxHeight = 200,
            Events =
            [
                new EventMappingDefinition("Click", "SaveCommand", IsAsync: true, Parameters: [new EventParameterDefinition("id", "int")]),
                new EventMappingDefinition("DoubleTapped", "InspectCommand", IsAsync: false, Parameters: [new EventParameterDefinition("e", "TappedEventArgs")]),
                new EventMappingDefinition("PointerMoved", "", IsAsync: false)
            ]
        };

        var gridNode = new AstNode
        {
            Id = "grid1", Name = "MainGrid", Type = ControlType.Grid,
            RowDefinitions = [GridLengthModel.Auto, GridLengthModel.Star(2)],
            ColumnDefinitions = [GridLengthModel.Pixel(150), GridLengthModel.Star()],
            Children = [gridChild1]
        };

        var dockPanel = new AstNode
        {
            Id = "dock1", Name = "MainDock", Type = ControlType.DockPanel,
            Children =
            [
                new AstNode { Id = "d_top", Name = "TopTxt", Type = ControlType.TextBox, Dock = DockPosition.Top, Watermark = "Enter \"name\"", Text = "abc", Events = [new EventMappingDefinition("TextChanged", "TextChangedCmd", IsAsync: false)] },
                new AstNode { Id = "d_bot", Name = "BotLbl", Type = ControlType.TextBlock, Dock = DockPosition.Bottom, Text = "Bottom", Bindings = [new BindingDefinition("Content", "AliasContent")] },
                new AstNode { Id = "d_left", Name = "LeftRb", Type = ControlType.RadioButton, Dock = DockPosition.Left, IsChecked = false, Bindings = [new BindingDefinition("Text", "RadioLabel")] },
                new AstNode { Id = "d_right", Name = "RightDg", Type = ControlType.DataGrid, Dock = DockPosition.Right, Events = [new EventMappingDefinition("CellEditEnded", "CellEdit", IsAsync: true)] }
            ]
        };

        var stackAndWrap = new AstNode
        {
            Id = "sp1", Name = "StackHoriz", Type = ControlType.StackPanel, Orientation = AFG.Core.Enums.Orientation.Horizontal,
            Children =
            [
                new AstNode { Id = "wp1", Name = "WrapVert", Type = ControlType.WrapPanel, Orientation = AFG.Core.Enums.Orientation.Vertical,
                    Children =
                    [
                        new AstNode { Id = "imgInit", Name = "ImgInit", Type = ControlType.PictureBox, InitBitmap = true, Width = 100, Height = 80, Stretch = Stretch.UniformToFill, AutoSize = true },
                        new AstNode { Id = "imgRel", Name = "ImgRel", Type = ControlType.Image, Source = "images/logo.png", UseRelativePath = true, Stretch = Stretch.Fill },
                        new AstNode { Id = "imgUrl", Name = "ImgUrl", Type = ControlType.PictureBox, Source = "https://example.com/a.png", UseRelativePath = false },
                        new AstNode { Id = "mpUrl", Name = "PlayerUrl", Type = ControlType.MediaPlayer, Source = "avares://App/Assets/m.mp4", UseRelativePath = false, AutoPlay = false, IsLooping = false, Events = [new EventMappingDefinition("FrameCaptured", "OnFrame", IsAsync: false), new EventMappingDefinition("MediaOpened", "OnOpened", IsAsync: true)] },
                        new AstNode { Id = "tp1", Name = "TimeP", Type = ControlType.TimePicker },
                        new AstNode { Id = "sld1", Name = "Sld", Type = ControlType.Slider, Minimum = 0, Maximum = 100, Value = 25, Events = [new EventMappingDefinition("ValueChanged", "ValChg", IsAsync: false)] }
                    ]
                }
            ]
        };

        var borderSingle = new AstNode
        {
            Id = "b_single", Name = "BorderSingle", Type = ControlType.Border,
            BoxShadow = new BoxShadowModel(0, 2, 6, 1, "#33000000", IsInset: true),
            CanvasRight = 10, CanvasBottom = 10,
            Children = [new AstNode { Id = "b_txt", Name = "SingleTxt", Type = ControlType.TextBlock, Text = "InBorder" }]
        };
        var borderMulti = new AstNode
        {
            Id = "b_multi", Name = "BorderMulti", Type = ControlType.Border,
            BoxShadow = new BoxShadowModel(0, 4, 8, 0, "#40000000", IsInset: false),
            Children = [new AstNode { Id = "bm1", Type = ControlType.Button }, new AstNode { Id = "bm2", Type = ControlType.Button }]
        };
        var scrollSingle = new AstNode
        {
            Id = "sv_single", Name = "ScrollSingle", Type = ControlType.ScrollViewer,
            Children = [new AstNode { Id = "sv1", Type = ControlType.TextBlock, Text = "Scroll" }]
        };
        var scrollMulti = new AstNode
        {
            Id = "sv_multi", Name = "ScrollMulti", Type = ControlType.ScrollViewer,
            Children = [new AstNode { Id = "svm1", Type = ControlType.Button }, new AstNode { Id = "svm2", Type = ControlType.Button }]
        };

        var extraNodes = new List<AstNode> { gridNode, dockPanel, stackAndWrap, borderSingle, borderMulti, scrollSingle, scrollMulti };
        extraNodes.AddRange(bindingNodes);

        if (includeDebugConsole)
        {
            extraNodes.Add(new AstNode { Id = "dbg1", Name = "DbgLog", Type = ControlType.DebugConsole, Width = 300, Height = 120, CanvasLeft = 20, CanvasTop = 400, Text = "" });
        }

        if (includeNonVisual)
        {
            extraNodes.AddRange([
                new AstNode { Id = "nv_tmr", Name = "MyTimer", Type = ControlType.DispatcherTimer, Interval = 500, Events = [new EventMappingDefinition("Tick", "OnTickCmd", IsAsync: true)] },
                new AstNode { Id = "nv_bgw", Name = "MyWorker", Type = ControlType.BackgroundWorker, Events = [new EventMappingDefinition("DoWork", "OnWorkCmd", IsAsync: false), new EventMappingDefinition("ProgressChanged", "OnProg", IsAsync: false), new EventMappingDefinition("RunWorkerCompleted", "OnDone", IsAsync: false)] },
                new AstNode { Id = "nv_bt", Name = "MyBt", Type = ControlType.BluetoothClient, Events = [new EventMappingDefinition("DataReceived", "OnBtData", IsAsync: false), new EventMappingDefinition("DeviceDiscovered", "OnBtFound", IsAsync: false), new EventMappingDefinition("Connected", "OnBtConn", IsAsync: false)] },
                new AstNode { Id = "nv_sp", Name = "MySerial", Type = ControlType.SerialPortService, Events = [new EventMappingDefinition("DataReceived", "OnSerData", IsAsync: false), new EventMappingDefinition("ErrorReceived", "OnSerErr", IsAsync: false), new EventMappingDefinition("PinChanged", "OnSerPin", IsAsync: false)] },
                new AstNode { Id = "nv_ofd", Name = "MyOpen", Type = ControlType.OpenFileDialog, Events = [new EventMappingDefinition("FileOk", "OnOpenOk", IsAsync: false)] },
                new AstNode { Id = "nv_sfd", Name = "MySave", Type = ControlType.SaveFileDialog, Events = [new EventMappingDefinition("FileOk", "OnSaveOk", IsAsync: false)] },
                new AstNode { Id = "nv_msg", Name = "MyMsg", Type = ControlType.MessageBox, Events = [new EventMappingDefinition("Confirmed", "OnConfirm", IsAsync: false)] },
                new AstNode { Id = "nv_fn", Name = "CustomSvc", Type = ControlType.LogicFunction, TargetLanguage = language, TargetNamespace = "DemoApp.Services", LogicFunction = new LogicFunctionDefinition { Name = "Compute", ReturnType = "int", Language = language } }
            ]);
        }

        return new FormDocument
        {
            ProjectName = "MegaMatrixApp",
            RootNamespace = "MegaMatrixApp",
            ViewClassName = "MegaMatrixView",
            ViewModelClassName = "MegaMatrixViewModel",
            Title = "Mega Matrix \"Demo\"",
            BackgroundColor = "#18181B",
            CanvasWidth = 1024,
            CanvasHeight = 768,
            MinWidth = 640,
            MinHeight = 480,
            MaxWidth = 1920,
            MaxHeight = 1080,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowState = WindowState.Maximized,
            SystemDecorations = SystemDecorations.BorderOnly,
            CanResize = false,
            Topmost = true,
            ShowInTaskbar = false,
            Icon = "Assets/app.ico",
            EnableDependencyInjection = includeServices,
            UseCompiledBindings = compiledBindings,
            ArchitectureMode = archMode,
            TargetLanguage = language,
            InjectedServices = includeServices
                ? [new ServiceDependencyDefinition("IOrderService", "OrderService", "Singleton"), new ServiceDependencyDefinition("IAuditService", null, "Scoped")]
                : [],
            LogicServices =
            [
                new LogicServiceDefinition
                {
                    ServiceName = "OrderEngine",
                    Namespace = "MegaMatrixApp.Services",
                    Language = language,
                    Functions = [new LogicFunctionDefinition { Name = "Run", ReturnType = "double", IsAsync = true, Language = language }]
                }
            ],
            Events =
            [
                new EventMappingDefinition("Loaded", "OnFormLoadedCommand", IsAsync: true),
                new EventMappingDefinition("SizeChanged", "OnFormResized", IsAsync: false),
                new EventMappingDefinition("KeyDown", "OnFormKey", IsAsync: false),
                new EventMappingDefinition("PointerPressed", "OnFormPress", IsAsync: false),
                new EventMappingDefinition("PointerReleased", "OnFormRelease", IsAsync: false),
                new EventMappingDefinition("Initialized", "", IsAsync: false)
            ],
            RootNode = new AstNode
            {
                Id = "root",
                Name = "RootCanvas",
                Type = ControlType.Canvas,
                Width = 1024,
                Height = 768,
                Children = extraNodes.ToImmutableList()
            }
        };
    }

    [Theory]
    [InlineData(TargetLanguage.CSharp, ArchitectureMode.Hybrid, true)]
    [InlineData(TargetLanguage.CSharp, ArchitectureMode.PureMvvm, false)]
    [InlineData(TargetLanguage.CSharp, ArchitectureMode.CodeBehind, true)]
    [InlineData(TargetLanguage.VisualBasic, ArchitectureMode.Hybrid, true)]
    [InlineData(TargetLanguage.VisualBasic, ArchitectureMode.PureMvvm, false)]
    [InlineData(TargetLanguage.VisualBasic, ArchitectureMode.CodeBehind, true)]
    [InlineData(TargetLanguage.FSharp, ArchitectureMode.Hybrid, true)]
    [InlineData(TargetLanguage.FSharp, ArchitectureMode.PureMvvm, false)]
    [InlineData(TargetLanguage.FSharp, ArchitectureMode.CodeBehind, true)]
    public void ViewAndViewModelGenerators_MegaMatrix_ShouldGenerateNonEmptyOutput(
        TargetLanguage language, ArchitectureMode archMode, bool compiledBindings)
    {
        var doc = CreateMegaDocument(language, archMode, compiledBindings);

        var csView = new CSharpMarkupViewGenerator().Generate(doc);
        var csVm = new MvvmViewModelGenerator().Generate(doc);
        var vbView = new VisualBasicViewGenerator().Generate(doc);
        var vbVm = new VisualBasicViewModelGenerator().Generate(doc);
        var fsView = new FSharpViewGenerator().Generate(doc);
        var fsVm = new FSharpViewModelGenerator().Generate(doc);

        csView.Content.Should().NotBeNullOrWhiteSpace();
        csVm.Content.Should().NotBeNullOrWhiteSpace();
        vbView.Content.Should().Contain("Public Class MegaMatrixView");
        vbVm.Content.Should().Contain("Public Class MegaMatrixViewModel");
        fsView.Content.Should().Contain("type MegaMatrixView()");
        fsVm.Content.Should().Contain("type MegaMatrixViewModel");

        // No DebugConsole, no non-visual, no services variant
        var minimal = new FormDocument { TargetLanguage = language, ArchitectureMode = archMode };
        new VisualBasicViewModelGenerator().Generate(minimal).Content.Should().Contain("Public Sub New()");
        new FSharpViewModelGenerator().Generate(minimal).Content.Should().Contain("inherit ObservableObject()");

        // DebugConsole without non-visual (covers F# ClearLogs method body)
        var dbgNoNv = CreateMegaDocument(language, archMode, compiledBindings, includeDebugConsole: true, includeNonVisual: false, includeServices: true);
        new FSharpViewModelGenerator().Generate(dbgNoNv).Content.Should().Contain("ClearLogs");
    }

    [Fact]
    public void ProjectExportService_AllLanguagesOptionsAndMultiForm_ShouldGenerateExpectedProjectFiles()
    {
        var svc = new ProjectExportService();

        foreach (var lang in new[] { TargetLanguage.CSharp, TargetLanguage.VisualBasic, TargetLanguage.FSharp })
        {
            var doc = CreateMegaDocument(lang, ArchitectureMode.Hybrid) with
            {
                LogicServices =
                [
                    new LogicServiceDefinition { ServiceName = "CSharpSvc", Language = TargetLanguage.CSharp, Functions = [new LogicFunctionDefinition { Name = "F1", ReturnType = "int" }] },
                    new LogicServiceDefinition { ServiceName = "VbSvc", Language = TargetLanguage.VisualBasic, Functions = [new LogicFunctionDefinition { Name = "F2", ReturnType = "string" }] },
                    new LogicServiceDefinition { ServiceName = "FsSvc", Language = TargetLanguage.FSharp, Functions = [new LogicFunctionDefinition { Name = "F3", ReturnType = "bool" }] },
                    new LogicServiceDefinition { ServiceName = "CppSvc", Language = TargetLanguage.Cpp, Functions = [new LogicFunctionDefinition { Name = "F4", ReturnType = "double", Parameters = [new FunctionParameter { Name = "x", Type = "double" }] }] }
                ]
            };

            var full = svc.GenerateFullProject(doc, new ProjectExportOptions(IncludeMobileProject: true, IncludeLicense: true, CustomProjectName: "CustomName"));
            full.Should().Contain(f => f.FileName.Contains(".slnx"));
            full.Should().Contain(f => f.FileName.Contains("CMakeLists.txt"));
            if (lang == TargetLanguage.CSharp)
            {
                full.Should().Contain(f => f.FileName.Contains("LICENSE"));
            }

            var codeBehindDoc = CreateMegaDocument(lang, ArchitectureMode.CodeBehind, includeDebugConsole: false, includeNonVisual: false, includeServices: false) with
            {
                BackgroundColor = null,
                MinWidth = null,
                MinHeight = null,
                MaxWidth = null,
                MaxHeight = null,
                Icon = null,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowState = WindowState.Normal,
                SystemDecorations = SystemDecorations.Full,
                CanResize = true,
                Topmost = false,
                ShowInTaskbar = true
            };
            var minimal = svc.GenerateFullProject(codeBehindDoc, new ProjectExportOptions(IncludeMobileProject: false, IncludeLicense: false));
            minimal.Should().NotBeEmpty();

            var multi = new FormProjectDefinition
            {
                ProjectName = "MultiSuite",
                RootNamespace = "MultiSuite",
                Title = "Multi Suite",
                InitialFormName = "MegaMatrixView",
                TargetLanguage = lang,
                Documents = [doc, doc with { ViewClassName = "SecondView", ViewModelClassName = "SecondViewModel" }]
            };
            svc.GenerateMultiFormProject(multi, new ProjectExportOptions(IncludeMobileProject: true, IncludeLicense: false)).Should().HaveCountGreaterThan(8);
        }
    }
}
