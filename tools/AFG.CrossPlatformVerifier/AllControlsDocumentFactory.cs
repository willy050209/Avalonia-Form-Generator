// filepath: tools/AFG.CrossPlatformVerifier/AllControlsDocumentFactory.cs
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO.Compression;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Models.Logic;
using AFG.Core.Serialization;

namespace AFG.CrossPlatformVerifier;

/// <summary>
/// 建立涵蓋全部 31 種 ControlType 與跨語言業務邏輯服務之 FormDocument 測試夾具工廠。
/// </summary>
public static class AllControlsDocumentFactory
{
    public static readonly IReadOnlyList<(TargetLanguage Language, ArchitectureMode Mode)> FullMatrix =
    [
        (TargetLanguage.CSharp, ArchitectureMode.Hybrid),
        (TargetLanguage.CSharp, ArchitectureMode.CodeBehind),
        (TargetLanguage.CSharp, ArchitectureMode.PureMvvm),
        (TargetLanguage.FSharp, ArchitectureMode.Hybrid),
        (TargetLanguage.FSharp, ArchitectureMode.CodeBehind),
        (TargetLanguage.FSharp, ArchitectureMode.PureMvvm),
        (TargetLanguage.VisualBasic, ArchitectureMode.Hybrid),
        (TargetLanguage.VisualBasic, ArchitectureMode.CodeBehind),
        (TargetLanguage.VisualBasic, ArchitectureMode.PureMvvm)
    ];

    /// <summary>
    /// 在目標夾具目錄產生合法 32x32 RGBA PNG 圖檔與全部 9 套 .afg.json 測試文件。
    /// </summary>
    public static async Task<List<(TargetLanguage Language, ArchitectureMode Mode, string FilePath)>> GenerateAllFixturesAsync(string fixturesDir)
    {
        Directory.CreateDirectory(fixturesDir);
        var assetPath = Path.Combine(fixturesDir, "sample_asset.png");
        await CreateSamplePngAsync(assetPath);

        var results = new List<(TargetLanguage, ArchitectureMode, string)>();
        foreach (var (lang, mode) in FullMatrix)
        {
            var doc = CreateAllControlsDocument(lang, mode, assetPath);
            var json = AfgSerializer.SerializeDocument(doc);
            var fileName = $"all_controls_{lang.ToString().ToLowerInvariant()}_{mode.ToString().ToLowerInvariant()}.afg.json";
            var fullPath = Path.Combine(fixturesDir, fileName);
            await File.WriteAllTextAsync(fullPath, json);
            results.Add((lang, mode, fullPath));
        }

        return results;
    }

    public static FormDocument CreateAllControlsDocument(TargetLanguage language, ArchitectureMode mode, string sampleAssetPath)
    {
        var tag = $"{GetLangPrefix(language)}{mode}";
        var projectName = $"AllControls{tag}";
        var rootNamespace = projectName;

        // 構建涵蓋全部 31 種 ControlType 的完整節點樹
        var rootCanvas = new AstNode
        {
            Id = "root_canvas",
            Name = "RootCanvas",
            Type = ControlType.Canvas,
            Width = 1280,
            Height = 960,
            Background = "#1E1E2E",
            Children =
            [
                // 1. Grid + 基礎控制項群組
                new AstNode
                {
                    Id = "main_grid",
                    Name = "MainGrid",
                    Type = ControlType.Grid,
                    CanvasLeft = 10,
                    CanvasTop = 10,
                    Width = 600,
                    Height = 400,
                    RowDefinitions = [new GridLengthModel(1, GridUnitType.Auto), new GridLengthModel(1, GridUnitType.Star)],
                    ColumnDefinitions = [new GridLengthModel(1, GridUnitType.Star), new GridLengthModel(1, GridUnitType.Star)],
                    Children =
                    [
                        new AstNode
                        {
                            Id = "submit_btn",
                            Name = "SubmitButton",
                            Type = ControlType.Button,
                            Content = "Submit",
                            Width = 120,
                            Height = 36,
                            GridRow = 0,
                            GridColumn = 0,
                            Background = "#3B82F6",
                            Foreground = "#FFFFFF",
                            Bindings = [new BindingDefinition { TargetProperty = "Content", ViewModelProperty = "ButtonTitle", Mode = BindingMode.OneWay }],
                            Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "SubmitCommand", IsAsync = false }]
                        },
                        new AstNode
                        {
                            Id = "input_txt",
                            Name = "InputTextBox",
                            Type = ControlType.TextBox,
                            Text = "InitialText",
                            Watermark = "Type here...",
                            Width = 220,
                            Height = 34,
                            GridRow = 0,
                            GridColumn = 1,
                            Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "InputText", Mode = BindingMode.TwoWay }],
                            Events = [new EventMappingDefinition { EventName = "TextChanged", CommandProperty = "InputChangedCommand", IsAsync = false }]
                        },
                        new AstNode
                        {
                            Id = "status_lbl",
                            Name = "StatusTextBlock",
                            Type = ControlType.TextBlock,
                            Text = "Ready",
                            GridRow = 1,
                            GridColumn = 0,
                            Foreground = "#E4E4E7",
                            FontSize = 14,
                            Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "InputText", Mode = BindingMode.OneWay }]
                        },
                        new AstNode
                        {
                            Id = "main_stack",
                            Name = "MainStackPanel",
                            Type = ControlType.StackPanel,
                            Orientation = Orientation.Vertical,
                            GridRow = 1,
                            GridColumn = 1,
                            Children =
                            [
                                new AstNode
                                {
                                    Id = "agree_chk",
                                    Name = "AgreeCheckBox",
                                    Type = ControlType.CheckBox,
                                    Content = "Agree Terms",
                                    IsChecked = true,
                                    Bindings = [new BindingDefinition { TargetProperty = "IsChecked", ViewModelProperty = "IsAgreed", Mode = BindingMode.TwoWay }]
                                },
                                new AstNode
                                {
                                    Id = "option_rad",
                                    Name = "OptionRadioButton",
                                    Type = ControlType.RadioButton,
                                    Content = "Option A",
                                    IsChecked = false,
                                    Bindings = [new BindingDefinition { TargetProperty = "IsChecked", ViewModelProperty = "IsOptionA", Mode = BindingMode.TwoWay }]
                                },
                                new AstNode
                                {
                                    Id = "vol_slider",
                                    Name = "VolumeSlider",
                                    Type = ControlType.Slider,
                                    Minimum = 0,
                                    Maximum = 100,
                                    Value = 50,
                                    Width = 180,
                                    Bindings = [new BindingDefinition { TargetProperty = "Value", ViewModelProperty = "SliderValue", Mode = BindingMode.TwoWay }]
                                },
                                new AstNode
                                {
                                    Id = "load_prg",
                                    Name = "LoadProgressBar",
                                    Type = ControlType.ProgressBar,
                                    Minimum = 0,
                                    Maximum = 100,
                                    Value = 75,
                                    Width = 180,
                                    Bindings = [new BindingDefinition { TargetProperty = "Value", ViewModelProperty = "ProgressValue", Mode = BindingMode.OneWay }]
                                }
                            ]
                        }
                    ]
                },

                // 2. DockPanel + WrapPanel + ScrollViewer + Border
                new AstNode
                {
                    Id = "main_dock",
                    Name = "MainDockPanel",
                    Type = ControlType.DockPanel,
                    CanvasLeft = 630,
                    CanvasTop = 10,
                    Width = 620,
                    Height = 320,
                    Children =
                    [
                        new AstNode
                        {
                            Id = "main_wrap",
                            Name = "MainWrapPanel",
                            Type = ControlType.WrapPanel,
                            Dock = DockPosition.Top,
                            Width = 600,
                            Height = 140,
                            Children =
                            [
                                new AstNode
                                {
                                    Id = "cat_combo",
                                    Name = "CategoryComboBox",
                                    Type = ControlType.ComboBox,
                                    Width = 140,
                                    Bindings =
                                    [
                                        new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "Categories", CustomDataType = "ObservableCollection<string>" },
                                        new BindingDefinition { TargetProperty = "SelectedIndex", ViewModelProperty = "SelectedCategoryIndex", CustomDataType = "int", Mode = BindingMode.TwoWay }
                                    ]
                                },
                                new AstNode
                                {
                                    Id = "items_list",
                                    Name = "ItemsListBox",
                                    Type = ControlType.ListBox,
                                    Width = 140,
                                    Height = 80,
                                    Bindings =
                                    [
                                        new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "ListItems", CustomDataType = "ObservableCollection<string>" },
                                        new BindingDefinition { TargetProperty = "SelectedItem", ViewModelProperty = "SelectedListItem", CustomDataType = "string?", Mode = BindingMode.TwoWay }
                                    ]
                                },
                                new AstNode
                                {
                                    Id = "evt_date",
                                    Name = "EventDatePicker",
                                    Type = ControlType.DatePicker,
                                    Bindings = [new BindingDefinition { TargetProperty = "SelectedDate", ViewModelProperty = "SelectedDate" }]
                                },
                                new AstNode
                                {
                                    Id = "evt_time",
                                    Name = "EventTimePicker",
                                    Type = ControlType.TimePicker,
                                    Bindings = [new BindingDefinition { TargetProperty = "SelectedTime", ViewModelProperty = "SelectedTime" }]
                                }
                            ]
                        },
                        new AstNode
                        {
                            Id = "main_scroll",
                            Name = "MainScrollViewer",
                            Type = ControlType.ScrollViewer,
                            Dock = DockPosition.Bottom,
                            Width = 300,
                            Height = 120,
                            Children =
                            [
                                new AstNode
                                {
                                    Id = "scroll_lbl",
                                    Name = "ScrollTextBlock",
                                    Type = ControlType.TextBlock,
                                    Text = "Scrollable Content"
                                }
                            ]
                        }
                    ]
                },

                // 3. Border + DataGrid + Image + PictureBox (Init & Asset) + MediaPlayer + DebugConsole
                new AstNode
                {
                    Id = "card_border",
                    Name = "CardBorder",
                    Type = ControlType.Border,
                    CanvasLeft = 10,
                    CanvasTop = 430,
                    Width = 220,
                    Height = 90,
                    Background = "#27272A",
                    BorderBrush = "#3B82F6",
                    BorderThickness = new ThicknessModel(2, 2, 2, 2),
                    CornerRadius = new CornerRadiusModel(8, 8, 8, 8),
                    BoxShadow = new BoxShadowModel(0, 4, 12, 0, "#40000000"),
                    Children =
                    [
                        new AstNode
                        {
                            Id = "border_btn",
                            Name = "BorderChildButton",
                            Type = ControlType.Button,
                            Content = "Inside Border"
                        }
                    ]
                },
                new AstNode
                {
                    Id = "users_grid",
                    Name = "UsersDataGrid",
                    Type = ControlType.DataGrid,
                    CanvasLeft = 250,
                    CanvasTop = 430,
                    Width = 320,
                    Height = 140,
                    Bindings = [new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "GridRows", CustomDataType = "ObservableCollection<string>" }]
                },
                new AstNode
                {
                    Id = "logo_image",
                    Name = "LogoImage",
                    Type = ControlType.Image,
                    CanvasLeft = 590,
                    CanvasTop = 350,
                    Width = 64,
                    Height = 64,
                    Source = sampleAssetPath,
                    UseRelativePath = true,
                    Stretch = Stretch.Uniform
                },
                new AstNode
                {
                    Id = "init_pic",
                    Name = "InitPictureBox",
                    Type = ControlType.PictureBox,
                    CanvasLeft = 670,
                    CanvasTop = 350,
                    Width = 64,
                    Height = 64,
                    InitBitmap = true,
                    BitmapBackgroundColor = "#112233",
                    Stretch = Stretch.Fill
                },
                new AstNode
                {
                    Id = "asset_pic",
                    Name = "AssetPictureBox",
                    Type = ControlType.PictureBox,
                    CanvasLeft = 750,
                    CanvasTop = 350,
                    Width = 64,
                    Height = 64,
                    Source = sampleAssetPath,
                    UseRelativePath = true,
                    Stretch = Stretch.UniformToFill
                },
                new AstNode
                {
                    Id = "video_player",
                    Name = "VideoPlayer",
                    Type = ControlType.MediaPlayer,
                    CanvasLeft = 830,
                    CanvasTop = 350,
                    Width = 320,
                    Height = 220,
                    Source = sampleAssetPath,
                    UseRelativePath = true,
                    AutoPlay = false,
                    IsLooping = true,
                    Volume = 0.75
                },
                new AstNode
                {
                    Id = "debug_console",
                    Name = "AppDebugConsole",
                    Type = ControlType.DebugConsole,
                    Text = "Verifier Console",
                    CanvasLeft = 10,
                    CanvasTop = 580,
                    Width = 560,
                    Height = 180
                },

                // 4. 不可視元件、通訊與對話方塊 (7 種) + 業務邏輯節點 (1 種)
                new AstNode
                {
                    Id = "poll_timer",
                    Name = "PollTimer",
                    Type = ControlType.DispatcherTimer,
                    Interval = 50,
                    Events = [new EventMappingDefinition { EventName = "Tick", CommandProperty = "TimerTickCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "bg_worker",
                    Name = "BgWorker",
                    Type = ControlType.BackgroundWorker,
                    Events = [new EventMappingDefinition { EventName = "DoWork", CommandProperty = "WorkerDoWorkCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "ble_client",
                    Name = "BleClient",
                    Type = ControlType.BluetoothClient,
                    Events =
                    [
                        new EventMappingDefinition { EventName = "Connected", CommandProperty = "BleConnectedCommand", IsAsync = false },
                        new EventMappingDefinition { EventName = "DataReceived", CommandProperty = "BleDataCommand", IsAsync = false }
                    ]
                },
                new AstNode
                {
                    Id = "com_port",
                    Name = "ComPort",
                    Type = ControlType.SerialPortService,
                    Events = [new EventMappingDefinition { EventName = "DataReceived", CommandProperty = "ComDataCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "open_dlg",
                    Name = "OpenDlg",
                    Type = ControlType.OpenFileDialog,
                    Events = [new EventMappingDefinition { EventName = "FileOk", CommandProperty = "FileOpenedCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "save_dlg",
                    Name = "SaveDlg",
                    Type = ControlType.SaveFileDialog,
                    Events = [new EventMappingDefinition { EventName = "FileOk", CommandProperty = "FileSavedCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "msg_box",
                    Name = "MsgBox",
                    Type = ControlType.MessageBox,
                    Events = [new EventMappingDefinition { EventName = "Confirmed", CommandProperty = "MsgConfirmedCommand", IsAsync = false }]
                },
                new AstNode
                {
                    Id = "ast_logic",
                    Name = "AstMathService",
                    Type = ControlType.LogicFunction,
                    TargetNamespace = "Verify.AstLogic",
                    TargetLanguage = TargetLanguage.CSharp,
                    LogicFunction = new LogicFunctionDefinition
                    {
                        Name = "Square",
                        ReturnType = "int",
                        IsAsync = false,
                        Language = TargetLanguage.CSharp,
                        Parameters = [new FunctionParameter { Name = "x", Type = "int" }],
                        CustomImplementation = "return x * x;"
                    }
                }
            ]
        };

        var logicServices = ImmutableList.Create(
            new LogicServiceDefinition
            {
                ServiceName = "MathCsLogic",
                Namespace = "Verify.Logic.CSharp",
                Language = TargetLanguage.CSharp,
                Description = "C# cross-platform logic verification service",
                Functions =
                [
                    new LogicFunctionDefinition
                    {
                        Name = "Add",
                        ReturnType = "int",
                        IsAsync = false,
                        Language = TargetLanguage.CSharp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "return a + b;"
                    },
                    new LogicFunctionDefinition
                    {
                        Name = "MultiplyAsync",
                        ReturnType = "int",
                        IsAsync = true,
                        Language = TargetLanguage.CSharp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "await Task.Yield();\nreturn a * b;"
                    }
                ]
            },
            new LogicServiceDefinition
            {
                ServiceName = "MathFsLogic",
                Namespace = "Verify.Logic.FSharp",
                Language = TargetLanguage.FSharp,
                Description = "F# cross-platform logic verification service",
                Functions =
                [
                    new LogicFunctionDefinition
                    {
                        Name = "Add",
                        ReturnType = "int",
                        IsAsync = false,
                        Language = TargetLanguage.FSharp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "a + b"
                    },
                    new LogicFunctionDefinition
                    {
                        Name = "MultiplyAsync",
                        ReturnType = "int",
                        IsAsync = true,
                        Language = TargetLanguage.FSharp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "task {\n    do! Task.Yield()\n    return a * b\n}"
                    }
                ]
            },
            new LogicServiceDefinition
            {
                ServiceName = "MathVbLogic",
                Namespace = "Verify.Logic.VisualBasic",
                Language = TargetLanguage.VisualBasic,
                Description = "VB.NET cross-platform logic verification service",
                Functions =
                [
                    new LogicFunctionDefinition
                    {
                        Name = "Add",
                        ReturnType = "int",
                        IsAsync = false,
                        Language = TargetLanguage.VisualBasic,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "Return a + b"
                    },
                    new LogicFunctionDefinition
                    {
                        Name = "MultiplyAsync",
                        ReturnType = "int",
                        IsAsync = true,
                        Language = TargetLanguage.VisualBasic,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "Return a * b"
                    }
                ]
            },
            new LogicServiceDefinition
            {
                ServiceName = "NativeMathLogic",
                Namespace = "Verify.Logic.Native",
                Language = TargetLanguage.Cpp,
                Description = "Native C++ P/Invoke logic verification service",
                Functions =
                [
                    new LogicFunctionDefinition
                    {
                        Name = "Add",
                        ReturnType = "int",
                        IsAsync = false,
                        Language = TargetLanguage.Cpp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "return a + b;"
                    },
                    new LogicFunctionDefinition
                    {
                        Name = "MultiplyAsync",
                        ReturnType = "int",
                        IsAsync = true,
                        Language = TargetLanguage.Cpp,
                        Parameters = [new FunctionParameter { Name = "a", Type = "int" }, new FunctionParameter { Name = "b", Type = "int" }],
                        CustomImplementation = "return a * b;"
                    }
                ]
            });

        return new FormDocument
        {
            ProjectName = projectName,
            RootNamespace = rootNamespace,
            ViewClassName = "MainFormView",
            ViewModelClassName = "MainFormViewModel",
            Title = $"All Controls Verifier ({tag})",
            BackgroundColor = "#1E1E2E",
            CanvasWidth = 1280,
            CanvasHeight = 960,
            MinWidth = 640,
            MinHeight = 480,
            TargetLanguage = language,
            ArchitectureMode = mode,
            EnableDependencyInjection = true,
            UseCompiledBindings = true,
            LogicServices = logicServices,
            RootNode = rootCanvas
        };
    }

    private static string GetLangPrefix(TargetLanguage lang) => lang switch
    {
        TargetLanguage.CSharp => "Cs",
        TargetLanguage.FSharp => "Fs",
        TargetLanguage.VisualBasic => "Vb",
        _ => "Cs"
    };

    /// <summary>
    /// 產生合法 32x32 4-channel RGBA PNG 圖檔（無外部圖片庫依賴）。
    /// </summary>
    public static async Task CreateSamplePngAsync(string filePath)
    {
        const int width = 32;
        const int height = 32;

        // Raw scanlines: 1 filter byte (0) + 32 * 4 RGBA bytes per row
        var rawData = new byte[height * (1 + width * 4)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 4);
            rawData[rowStart] = 0; // Filter None
            for (var x = 0; x < width; x++)
            {
                var px = rowStart + 1 + x * 4;
                rawData[px + 0] = (byte)((x * 8) & 0xFF); // R
                rawData[px + 1] = (byte)((y * 8) & 0xFF); // G
                rawData[px + 2] = 200;                    // B
                rawData[px + 3] = 255;                    // A
            }
        }

        byte[] compressed;
        using (var ms = new MemoryStream())
        {
            using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(rawData, 0, rawData.Length);
            }
            compressed = ms.ToArray();
        }

        using var outMs = new MemoryStream();
        outMs.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]); // PNG Signature

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // color type RGBA
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WriteChunk(outMs, "IHDR"u8, ihdr);
        WriteChunk(outMs, "IDAT"u8, compressed);
        WriteChunk(outMs, "IEND"u8, []);

        await File.WriteAllBytesAsync(filePath, outMs.ToArray());
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
        stream.Write(lenBytes);
        stream.Write(type);
        stream.Write(data);

        var crcInput = new byte[type.Length + data.Length];
        type.CopyTo(crcInput);
        data.CopyTo(crcInput.AsSpan(type.Length));
        var crc = ComputeCrc32(crcInput);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        stream.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
            }
        }
        return crc ^ 0xFFFFFFFF;
    }
}
