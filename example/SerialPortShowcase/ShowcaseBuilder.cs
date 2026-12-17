// filepath: example/SerialPortShowcase/ShowcaseBuilder.cs
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Serialization;
using AFG.Generators.ProjectExport;

namespace SerialPortShowcase;

/// <summary>
/// 跨平台序列埠 (UART / RS-232 / USB-TTL / Linux PTY) 通訊展示範例 (SerialPortShowcase) 的純 C# AST 建構器。
/// </summary>
public static class ShowcaseBuilder
{
    public static FormDocument BuildDocument()
    {
        return new FormDocument
        {
            SchemaVersion = "1.0",
            ProjectName = "SerialPortShowcase",
            RootNamespace = "SerialPortShowcase",
            ViewClassName = "SerialPortShowcaseView",
            ViewModelClassName = "SerialPortShowcaseViewModel",
            Title = "跨平台序列埠元件通訊示範 (SerialPortService)",
            BackgroundColor = "#0F172A",
            CanvasWidth = 680,
            CanvasHeight = 740,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            WindowState = WindowState.Normal,
            CanResize = true,
            Topmost = false,
            ShowInTaskbar = true,
            SystemDecorations = SystemDecorations.Full,
            EnableDependencyInjection = true,
            UseCompiledBindings = true,
            ArchitectureMode = ArchitectureMode.Hybrid,
            TargetLanguage = TargetLanguage.CSharp,
            RootNode = new AstNode
            {
                Id = "rootCanvas",
                Name = "RootCanvas",
                Type = ControlType.Canvas,
                Width = 680,
                Height = 740,
                Background = "#0F172A",
                Children =
                [
                    BuildHeaderCard(),
                    BuildPortConfigCard(),
                    BuildTransmitCard(),
                    new AstNode
                    {
                        Id = "serialConsole",
                        Name = "serialConsole",
                        Type = ControlType.DebugConsole,
                        CanvasLeft = 20,
                        CanvasTop = 492,
                        Width = 640,
                        Height = 228,
                        Background = "#09090B"
                    },
                    new AstNode
                    {
                        Id = "uartPortService",
                        Name = "UartPortService",
                        Type = ControlType.SerialPortService
                    }
                ]
            }
        };
    }

    private static AstNode BuildHeaderCard() => new()
    {
        Id = "cardHeader",
        Name = "CardHeader",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 16,
        Width = 640,
        Height = 94,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblTitle",
                Name = "LblTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 14,
                Text = "Serial Port Showcase (COM / ttyUSB / Linux PTY)",
                Foreground = "#F8FAFC",
                FontSize = 18,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "lblSubtitle",
                Name = "LblSubtitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 44,
                Text = "System.IO.Ports cross-platform UART discovery, TX/RX streaming & error event handling",
                Foreground = "#94A3B8",
                FontSize = 12
            },
            new AstNode
            {
                Id = "lblStatus",
                Name = "LblStatus",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 68,
                Text = "狀態：序列埠未開啟",
                Foreground = "#FBBF24",
                FontSize = 12,
                FontWeight = "SemiBold",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "StatusText", Mode = BindingMode.OneWay }]
            }
        ]
    };

    private static AstNode BuildPortConfigCard() => new()
    {
        Id = "cardPortConfig",
        Name = "CardPortConfig",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 124,
        Width = 640,
        Height = 166,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblConfigTitle",
                Name = "LblConfigTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 12,
                Text = "1. 序列埠偵測與通訊參數 (Port & BaudRate)",
                Foreground = "#60A5FA",
                FontSize = 13,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "btnRefreshPorts",
                Name = "BtnRefreshPorts",
                Type = ControlType.Button,
                CanvasLeft = 20,
                CanvasTop = 42,
                Width = 140,
                Height = 34,
                Content = "掃描可用埠位",
                Background = "#2563EB",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "RefreshPortsCommand" }]
            },
            new AstNode
            {
                Id = "cmbPorts",
                Name = "CmbPorts",
                Type = ControlType.ComboBox,
                CanvasLeft = 172,
                CanvasTop = 42,
                Width = 278,
                Height = 34,
                Bindings =
                [
                    new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "AvailablePorts", CustomDataType = "ObservableCollection<string>" },
                    new BindingDefinition { TargetProperty = "SelectedItem", ViewModelProperty = "SelectedPort", CustomDataType = "string?", Mode = BindingMode.TwoWay }
                ]
            },
            new AstNode
            {
                Id = "cmbBaudRate",
                Name = "CmbBaudRate",
                Type = ControlType.ComboBox,
                CanvasLeft = 462,
                CanvasTop = 42,
                Width = 158,
                Height = 34,
                Bindings =
                [
                    new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "BaudRates", CustomDataType = "ObservableCollection<int>" },
                    new BindingDefinition { TargetProperty = "SelectedItem", ViewModelProperty = "SelectedBaudRate", CustomDataType = "int", Mode = BindingMode.TwoWay }
                ]
            },
            new AstNode
            {
                Id = "txtPortInput",
                Name = "TxtPortInput",
                Type = ControlType.TextBox,
                CanvasLeft = 20,
                CanvasTop = 86,
                Width = 330,
                Height = 34,
                Text = "COM1",
                Watermark = "埠位路徑 (Windows: COM1 / Linux: /dev/ttyUSB0, /dev/pts/X)",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "PortNameInput", Mode = BindingMode.TwoWay }]
            },
            new AstNode
            {
                Id = "btnOpenPort",
                Name = "BtnOpenPort",
                Type = ControlType.Button,
                CanvasLeft = 364,
                CanvasTop = 86,
                Width = 124,
                Height = 34,
                Content = "開啟序列埠",
                Background = "#059669",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "OpenPortCommand" }]
            },
            new AstNode
            {
                Id = "btnClosePort",
                Name = "BtnClosePort",
                Type = ControlType.Button,
                CanvasLeft = 498,
                CanvasTop = 86,
                Width = 122,
                Height = 34,
                Content = "關閉序列埠",
                Background = "#DC2626",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "ClosePortCommand" }]
            },
            new AstNode
            {
                Id = "lblPortHint",
                Name = "LblPortHint",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 132,
                Text = "提示：Windows 可使用真實 COM 埠；Raspberry Pi / Linux 亦支援 /dev/ttyUSB*、/dev/ttyAMA* 或 PTY 虛擬對。",
                Foreground = "#94A3B8",
                FontSize = 11
            }
        ]
    };

    private static AstNode BuildTransmitCard() => new()
    {
        Id = "cardTransmit",
        Name = "CardTransmit",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 304,
        Width = 640,
        Height = 172,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblTxTitle",
                Name = "LblTxTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 12,
                Text = "2. 序列埠資料傳送與接收驗證 (TX / RX / Error Events)",
                Foreground = "#60A5FA",
                FontSize = 13,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "txtTxPayload",
                Name = "TxtTxPayload",
                Type = ControlType.TextBox,
                CanvasLeft = 20,
                CanvasTop = 44,
                Width = 468,
                Height = 36,
                Text = "AT+PING",
                Watermark = "輸入要寫入序列埠的指令或資料...",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "OutgoingText", Mode = BindingMode.TwoWay }]
            },
            new AstNode
            {
                Id = "btnSendTx",
                Name = "BtnSendTx",
                Type = ControlType.Button,
                CanvasLeft = 498,
                CanvasTop = 44,
                Width = 122,
                Height = 36,
                Content = "送出資料",
                Background = "#7C3AED",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "SendTextCommand" }]
            },
            new AstNode
            {
                Id = "chkAppendCrLf",
                Name = "ChkAppendCrLf",
                Type = ControlType.CheckBox,
                CanvasLeft = 20,
                CanvasTop = 92,
                Content = "結尾自動附加 \\r\\n",
                IsChecked = true,
                Bindings = [new BindingDefinition { TargetProperty = "IsChecked", ViewModelProperty = "AppendNewLine", Mode = BindingMode.TwoWay }]
            },
            new AstNode
            {
                Id = "lblLastRx",
                Name = "LblLastRx",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 132,
                Text = "最新接收：(尚無資料)",
                Foreground = "#34D399",
                FontSize = 12,
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "LastReceivedText", Mode = BindingMode.OneWay }]
            }
        ]
    };

    public static string SerializeToJson(FormDocument document) =>
        AfgSerializer.SerializeDocument(document);

    public static async Task ExportProjectAsync(FormDocument document, string outputDirectory)
    {
        var exportService = new ProjectExportService();
        var options = new ProjectExportOptions(
            IncludeMobileProject: false,
            CustomProjectName: document.ProjectName ?? "SerialPortShowcase"
        );
        await exportService.ExportToFolderAsync(document, outputDirectory, options);
    }
}
