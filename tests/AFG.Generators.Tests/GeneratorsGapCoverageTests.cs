using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Logic;
using AFG.Generators.CSharpMarkup;
using AFG.Generators.FSharp;
using AFG.Generators.Logic;
using AFG.Generators.Mvvm;
using AFG.Generators.VisualBasic;
using FluentAssertions;

namespace AFG.Generators.Tests;

public class GeneratorsGapCoverageTests
{
    [Fact]
    public void ViewAndViewModel_EdgeBranchesEventsFalseBooleansAndUnknownTypes_ShouldBeCovered()
    {
        var doc = new FormDocument
        {
            RootNamespace = "EdgeApp.Shared",
            ViewClassName = "EdgeView",
            ViewModelClassName = "EdgeViewModel",
            ArchitectureMode = ArchitectureMode.Hybrid,
            UseCompiledBindings = true,
            InjectedServices = [new ServiceDependencyDefinition("CustomService", "CustomService")],
            Events =
            [
                new EventMappingDefinition("CustomFormEvent", "OnCmd"),
                new EventMappingDefinition("Loaded", "")
            ],
            RootNode = new AstNode
            {
                Id = "",
                Name = "",
                Type = (ControlType)999,
                Children =
                [
                    new AstNode { Id = "c1", Name = "Btn1", Type = ControlType.Button, Bindings = [new BindingDefinition("Text", "BtnLbl", BindingMode.OneWayToSource), new BindingDefinition("Content", "   ")], Events = [new EventMappingDefinition("Tapped", "TapCmd", "constVal", false, IsConstantParameter: true), new EventMappingDefinition("PointerPressed", "PressCmd", "VmArg", false), new EventMappingDefinition("PointerReleased", "RelCmd", IsAsync: false), new EventMappingDefinition("KeyDown", "KeyCmd", IsAsync: false), new EventMappingDefinition("KeyUp", "KeyUpCmd", IsAsync: false), new EventMappingDefinition("SelectionChanged", "SelCmd", IsAsync: false), new EventMappingDefinition("MediaEnded", "EndCmd", IsAsync: false), new EventMappingDefinition("UnknownEvt", "UnkCmd", IsAsync: false)] },
                    new AstNode { Id = "c2", Name = "Tb1", Type = ControlType.TextBox, Bindings = [new BindingDefinition("Content", "TbText", BindingMode.TwoWay)] },
                    new AstNode { Id = "c3", Name = "ChkFalse", Type = ControlType.CheckBox, IsChecked = false, Bindings = [new BindingDefinition("IsChecked", "IsOpt", CustomDataType: "bool?")] },
                    new AstNode { Id = "c4", Name = "MpFalse", Type = ControlType.MediaPlayer, AutoPlay = false, IsLooping = false, Source = "https://cdn.example.com/a.mp4", UseRelativePath = true, Bindings = [new BindingDefinition("AutoPlay", "AutoPlayFlag"), new BindingDefinition("IsLooping", "LoopFlag"), new BindingDefinition("Source", "MediaUrl")] },
                    new AstNode { Id = "c5", Name = "SldInt", Type = ControlType.Slider, Value = 7, Bindings = [new BindingDefinition("Value", "IntSlider", CustomDataType: "int"), new BindingDefinition("Value", "IntList", CustomDataType: "List<string>")] },
                    new AstNode { Id = "c6", Name = "PicRel", Type = ControlType.Image, Source = "a/b.png", UseRelativePath = true, BitmapBackgroundColor = null, InitBitmap = true, Bindings = [new BindingDefinition("Source", "ImgProp")] },
                    new AstNode { Id = "c7", Name = "DbgTitle", Type = ControlType.DebugConsole, Text = "My Console" },
                    new AstNode { Id = "nv1", Name = "DupNv", Type = ControlType.DispatcherTimer },
                    new AstNode { Id = "nv2", Name = "DupNv", Type = ControlType.DispatcherTimer },
                    new AstNode { Id = "nv3", Name = "BgW", Type = ControlType.BackgroundWorker, Events = [new EventMappingDefinition("DoWork", "W"), new EventMappingDefinition("ProgressChanged", "P"), new EventMappingDefinition("RunWorkerCompleted", "C")] },
                    new AstNode { Id = "nv4", Name = "Bt", Type = ControlType.BluetoothClient, Events = [new EventMappingDefinition("DeviceDiscovered", "Dd"), new EventMappingDefinition("Disconnected", "Dc"), new EventMappingDefinition("DataReceived", "Dr")] },
                    new AstNode { Id = "nv5", Name = "Ser", Type = ControlType.SerialPortService, Events = [new EventMappingDefinition("ErrorReceived", "Er"), new EventMappingDefinition("PinChanged", "Pc"), new EventMappingDefinition("DataReceived", "Sd")] },
                    new AstNode { Id = "nv6", Name = "Msg", Type = ControlType.MessageBox, Events = [new EventMappingDefinition("Confirmed", "Cf")] },
                    new AstNode { Id = "nv7", Name = "Ofd", Type = ControlType.OpenFileDialog, Events = [new EventMappingDefinition("FileOk", "Fo")] }
                ]
            }
        };

        foreach (var arch in new[] { ArchitectureMode.Hybrid, ArchitectureMode.CodeBehind, ArchitectureMode.PureMvvm })
        {
            foreach (var compiled in new[] { true, false })
            {
                var d = doc with { ArchitectureMode = arch, UseCompiledBindings = compiled };
                new CSharpMarkupViewGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
                new MvvmViewModelGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
                new VisualBasicViewGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
                new VisualBasicViewModelGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
                new FSharpViewGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
                new FSharpViewModelGenerator().Generate(d).Content.Should().NotBeNullOrEmpty();
            }
        }

        MvvmViewModelGenerator.NormalizePropertyName("").Should().Be("Value");
        MvvmViewModelGenerator.NormalizeCommandName("").Should().Be("ExecuteCommand");
        MvvmViewModelGenerator.NormalizeCommandName("OnSaveCommand").Should().Be("SaveCommand");
        MvvmViewModelGenerator.NormalizeCommandName("On").Should().Be("OnCommand");
    }

    [Fact]
    public void Generators_AdditionalTypeMappingsStylingAndSanitizeBranches_ShouldBeCovered()
    {
        // Cover all alias casing variants in MapToVBType & MapToFSharpType + style gating on Image/Canvas/TextBlock
        string[] aliasTypes =
        [
            "String", "String?", "Int32", "Int32?", "Int64", "Double", "Double?", "Single", "Single?",
            "Boolean", "Boolean?", "Decimal", "Decimal?", "Object", "DateTime", "DateTime?",
            "DateTimeOffset", "DateTimeOffset?", "AFG.Core.Enums.MediaState", "AFG.Core.Enums.Stretch",
            "Avalonia.Media.IImage", "Avalonia.Media.Imaging.Bitmap", "Avalonia.Media.Imaging.WriteableBitmap"
        ];

        var nodes = new List<AstNode>();
        for (int i = 0; i < aliasTypes.Length; i++)
        {
            nodes.Add(new AstNode
            {
                Id = $"a_{i}",
                Name = $"Alias{i}",
                Type = ControlType.TextBox,
                Bindings = [new BindingDefinition("Text", $"Prop_{i}", BindingMode.Default, CustomDataType: aliasTypes[i])]
            });
        }

        // Trigger HasBackground=false (Image/PictureBox with Background), HasForegroundAndFont=false (Canvas/TextBlock/Image/DebugConsole),
        // HasPadding=false & HasBorderProperties=false (Canvas/TextBlock/Image), ExtractInitialValue edge branches
        nodes.AddRange([
            new AstNode
            {
                Id = "styled_img", Name = "StyledImg", Type = ControlType.PictureBox,
                Background = "#111111", Foreground = "#222222", FontSize = 14, FontWeight = "Bold",
                Padding = new AFG.Core.Models.Common.ThicknessModel(2,2,2,2), BorderBrush = "#333333",
                BorderThickness = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                CornerRadius = new AFG.Core.Models.Common.CornerRadiusModel(3,3,3,3),
                Source = "img.png", UseRelativePath = false
            },
            new AstNode
            {
                Id = "styled_tb", Name = "StyledTb", Type = ControlType.TextBlock,
                Padding = new AFG.Core.Models.Common.ThicknessModel(2,2,2,2), BorderBrush = "#333333",
                BorderThickness = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                CornerRadius = new AFG.Core.Models.Common.CornerRadiusModel(3,3,3,3),
                Header = "Hdr", Watermark = "Wm", IsChecked = false, Value = 1, Minimum = 0, Maximum = 10, FontSize = 11,
                Bindings = [new BindingDefinition("Header", "BoundHeader"), new BindingDefinition("Watermark", "BoundWm"), new BindingDefinition("IsChecked", "BoundChk"), new BindingDefinition("Value", "BoundVal"), new BindingDefinition("Minimum", "BoundMin"), new BindingDefinition("Maximum", "BoundMax"), new BindingDefinition("FontSize", "BoundFs")]
            },
            new AstNode
            {
                Id = "styled_cvs", Name = "StyledCvs", Type = ControlType.Canvas,
                Foreground = "#FFFFFF", FontSize = 12,
                Padding = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                BorderBrush = "#444444", BorderThickness = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                CornerRadius = new AFG.Core.Models.Common.CornerRadiusModel(2,2,2,2)
            },
            new AstNode
            {
                Id = "cmd_multi", Name = "CmdMulti", Type = ControlType.Button,
                Events =
                [
                    new EventMappingDefinition("Click", "SharedCmd", IsAsync: false),
                    new EventMappingDefinition("Tapped", "SharedCmd", IsAsync: false, Parameters: [new EventParameterDefinition("", "")])
                ]
            },
            new AstNode { Id = "nv_noname", Name = "", Type = ControlType.DispatcherTimer },
            new AstNode { Id = "nv_loaded", Name = "FrmEvtBtn", Type = ControlType.Button, Events = [new EventMappingDefinition("Loaded", "OnL"), new EventMappingDefinition("Unloaded", "OnU"), new EventMappingDefinition("MediaOpened", "OnMo"), new EventMappingDefinition("MediaEnded", "OnMe"), new EventMappingDefinition("Connected", "OnCn")] }
        ]);

        var doc = new FormDocument
        {
            RootNamespace = "AliasNs",
            ViewClassName = "AliasView",
            ViewModelClassName = "AliasViewModel",
            ArchitectureMode = ArchitectureMode.Hybrid,
            UseCompiledBindings = false,
            RootNode = new AstNode
            {
                Id = "root", Name = "Root", Type = ControlType.Canvas,
                Foreground = "#FFFFFF", FontSize = 12, Padding = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                BorderBrush = "#444", BorderThickness = new AFG.Core.Models.Common.ThicknessModel(1,1,1,1),
                Children = nodes.ToImmutableList()
            }
        };

        new CSharpMarkupViewGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();
        new MvvmViewModelGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();
        new VisualBasicViewGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();
        new VisualBasicViewModelGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();
        new FSharpViewGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();
        new FSharpViewModelGenerator().Generate(doc).Content.Should().NotBeNullOrEmpty();

        // CodeBehind + Form events Unloaded / Unknown
        var cbDoc = doc with
        {
            ArchitectureMode = ArchitectureMode.CodeBehind,
            Events = [new EventMappingDefinition("Unloaded", "FormUnloaded"), new EventMappingDefinition("Other", "Other")]
        };
        new VisualBasicViewGenerator().Generate(cbDoc).Content.Should().NotBeNullOrEmpty();
        new FSharpViewGenerator().Generate(cbDoc).Content.Should().NotBeNullOrEmpty();
        new CSharpMarkupViewGenerator().Generate(cbDoc).Content.Should().NotBeNullOrEmpty();

        // ProjectExportService.SanitizeProjectName edge inputs
        AFG.Generators.ProjectExport.ProjectExportService.SanitizeProjectName(null).Should().Be("AvaloniaApp");
        AFG.Generators.ProjectExport.ProjectExportService.SanitizeProjectName("   ").Should().Be("AvaloniaApp");
        AFG.Generators.ProjectExport.ProjectExportService.SanitizeProjectName("..\\../:<>*?|\"").Should().Be("AvaloniaApp");
        AFG.Generators.ProjectExport.ProjectExportService.SanitizeProjectName("My..App/Name").Should().Be("MyAppName");

        // MultiForm edge cases (empty Documents list throws ArgumentException & custom FormCodeGenerator constructor)
        var customSvc = new AFG.Generators.ProjectExport.ProjectExportService(new FormCodeGenerator());
        Action emptyCs = () => customSvc.GenerateMultiFormProject(new FormProjectDefinition { ProjectName = "Empty", Documents = [] });
        emptyCs.Should().Throw<ArgumentException>();
        customSvc.GenerateFSharpProject(new FormProjectDefinition { ProjectName = "EmptyFs", TargetLanguage = TargetLanguage.FSharp, Documents = [doc] }, new AFG.Generators.ProjectExport.ProjectExportOptions(IncludeMobileProject: false)).Should().NotBeEmpty();
        customSvc.GenerateVisualBasicProject(new FormProjectDefinition { ProjectName = "EmptyVb", TargetLanguage = TargetLanguage.VisualBasic, Documents = [doc] }, new AFG.Generators.ProjectExport.ProjectExportOptions(IncludeMobileProject: false)).Should().NotBeEmpty();
    }

    [Fact]
    public void LogicGenerators_AllRemainingNullAndDefaultBranches_ShouldBeCovered()
    {
        var vbAsyncCustom = new LogicServiceDefinition
        {
            ServiceName = "CustomVbSvc",
            Namespace = "",
            Language = TargetLanguage.VisualBasic,
            Functions =
            [
                new LogicFunctionDefinition { Name = "RunAsync", ReturnType = "void", IsAsync = true, CustomImplementation = "' line 1\nReturn" },
                new LogicFunctionDefinition { Name = "CalcAsync", ReturnType = "int", IsAsync = true, CustomImplementation = "Return 42" }
            ]
        };
        var (_, impl) = VisualBasicLogicGenerator.Generate(vbAsyncCustom);
        impl.Content.Should().Contain("' line 1").And.Contain("Return 42");

        var cppVoidSync = new LogicServiceDefinition
        {
            ServiceName = "VoidNativeSvc",
            Namespace = "My.Native",
            Functions =
            [
                new LogicFunctionDefinition { Name = "NoArgsSync", ReturnType = "void", IsAsync = false },
                new LogicFunctionDefinition { Name = "NoArgsAsync", ReturnType = "void", IsAsync = true },
                new LogicFunctionDefinition { Name = "ValAsync", ReturnType = "int", IsAsync = true }
            ]
        };
        CppLogicGenerator.GenerateNative(cppVoidSync, "VoidLib").CppFile.Content.Should().Contain("VoidNativeSvc_NoArgsSync");
        CppLogicGenerator.GenerateCSharpBridge(cppVoidSync, "VoidLib").Content.Should().Contain("Task NoArgsAsync(");
        CppLogicGenerator.GenerateFSharpBridge(cppVoidSync, "VoidLib").Content.Should().Contain("NoArgsAsync(");
        CppLogicGenerator.GenerateVisualBasicBridge(cppVoidSync, "VoidLib").Content.Should().Contain("Function NoArgsAsync(");

        var vbSyncCustom = new LogicServiceDefinition
        {
            ServiceName = "SyncCustomVb",
            Namespace = "VbNs",
            Language = TargetLanguage.VisualBasic,
            Functions =
            [
                new LogicFunctionDefinition { Name = "Calc", ReturnType = "int", IsAsync = false, CustomImplementation = "Return 7" },
                new LogicFunctionDefinition { Name = "Run", ReturnType = "void", IsAsync = false, CustomImplementation = "Dim x = 1" }
            ]
        };
        VisualBasicLogicGenerator.Generate(vbSyncCustom).ImplementationFile.Content.Should().Contain("Return 7");

        // MvvmViewModelGenerator MediaPlayer relative path + null BitmapBackgroundColor
        var mediaRelDoc = new FormDocument
        {
            RootNamespace = "RelNs",
            RootNode = new AstNode
            {
                Id = "r", Type = ControlType.Canvas,
                Children =
                [
                    new AstNode { Id = "mp", Name = "Mp", Type = ControlType.MediaPlayer, Source = "media/clip.mp4", UseRelativePath = true, Bindings = [new BindingDefinition("Source", "ClipPath")] },
                    new AstNode { Id = "mpShared", Name = "Mp2", Type = ControlType.MediaPlayer, Source = "media/clip2.mp4", UseRelativePath = true, Bindings = [new BindingDefinition("Source", "ClipPath2")] }
                ]
            }
        };
        new MvvmViewModelGenerator().Generate(mediaRelDoc with { RootNamespace = "MyApp.Shared" }).Content.Should().Contain("avares://MyApp.Shared/Assets/clip.mp4");
        new MvvmViewModelGenerator().Generate(mediaRelDoc).Content.Should().Contain("avares://RelNs.Shared/Assets/clip.mp4");
    }
}
