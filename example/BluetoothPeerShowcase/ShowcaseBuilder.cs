// filepath: example/BluetoothPeerShowcase/ShowcaseBuilder.cs
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Serialization;
using AFG.Generators.ProjectExport;

namespace BluetoothPeerShowcase;

/// <summary>
/// 跨平台雙裝置藍牙 RFCOMM 通訊展示範例 (BluetoothPeerShowcase) 的純 C# AST 建構器。
/// <para>
/// 示範 Windows 本機與 Raspberry Pi 4 透過 AFG 生成之原生 RFCOMM <c>IBluetoothClient</c>
/// 進行裝置探索、伺服端監聽 (StartListening)、客戶端連線 (Connect) 與雙向 UTF-8 訊息收發。
/// </para>
/// </summary>
public static class ShowcaseBuilder
{
    public static FormDocument BuildDocument()
    {
        return new FormDocument
        {
            SchemaVersion = "1.0",
            ProjectName = "BluetoothPeerShowcase",
            RootNamespace = "BluetoothPeerShowcase",
            ViewClassName = "BluetoothPeerShowcaseView",
            ViewModelClassName = "BluetoothPeerShowcaseViewModel",
            Title = "雙裝置藍牙 RFCOMM 通訊示範 (Windows ↔ Raspberry Pi 4)",
            BackgroundColor = "#0F172A",
            CanvasWidth = 680,
            CanvasHeight = 760,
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
                Height = 760,
                Background = "#0F172A",
                Children =
                [
                    BuildHeaderCard(),
                    BuildDiscoveryCard(),
                    BuildConnectionCard(),
                    BuildMessagingCard(),
                    new AstNode
                    {
                        Id = "btConsole",
                        Name = "btConsole",
                        Type = ControlType.DebugConsole,
                        CanvasLeft = 20,
                        CanvasTop = 530,
                        Width = 640,
                        Height = 210,
                        Background = "#09090B"
                    },
                    new AstNode
                    {
                        Id = "bluetoothPeerClient",
                        Name = "BluetoothPeerClient",
                        Type = ControlType.BluetoothClient,
                        Events =
                        [
                            new EventMappingDefinition { EventName = "Connected", CommandProperty = "PeerConnectedCommand" },
                            new EventMappingDefinition { EventName = "Disconnected", CommandProperty = "PeerDisconnectedCommand" }
                        ]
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
                Text = "Bluetooth RFCOMM Peer Showcase",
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
                Text = "Cross-platform Classic Bluetooth RFCOMM (Windows Winsock2 ↔ Raspberry Pi BlueZ)",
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
                Text = "狀態：就緒（未連線 / 未監聽）",
                Foreground = "#38BDF8",
                FontSize = 12,
                FontWeight = "SemiBold",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "StatusText", Mode = BindingMode.OneWay }]
            }
        ]
    };

    private static AstNode BuildDiscoveryCard() => new()
    {
        Id = "cardDiscovery",
        Name = "CardDiscovery",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 124,
        Width = 640,
        Height = 132,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblDiscoveryTitle",
                Name = "LblDiscoveryTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 12,
                Text = "1. 已配對藍牙裝置探索與通道設定 (Discovery & RFCOMM Channel)",
                Foreground = "#60A5FA",
                FontSize = 13,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "btnDiscover",
                Name = "BtnDiscover",
                Type = ControlType.Button,
                CanvasLeft = 20,
                CanvasTop = 42,
                Width = 150,
                Height = 34,
                Content = "掃描已配對裝置",
                Background = "#2563EB",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "DiscoverDevicesCommand" }]
            },
            new AstNode
            {
                Id = "cmbPaired",
                Name = "CmbPaired",
                Type = ControlType.ComboBox,
                CanvasLeft = 182,
                CanvasTop = 42,
                Width = 438,
                Height = 34,
                Bindings =
                [
                    new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "PairedDevices", CustomDataType = "ObservableCollection<string>" },
                    new BindingDefinition { TargetProperty = "SelectedItem", ViewModelProperty = "SelectedDevice", CustomDataType = "string?", Mode = BindingMode.TwoWay }
                ]
            },
            new AstNode
            {
                Id = "txtTargetMac",
                Name = "TxtTargetMac",
                Type = ControlType.TextBox,
                CanvasLeft = 20,
                CanvasTop = 86,
                Width = 460,
                Height = 34,
                Text = "loopback://00:00:00:00:00:00",
                Watermark = "目標藍牙 MAC (如 AA:BB:CC:DD:EE:FF) 或 loopback://",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "TargetAddress", Mode = BindingMode.TwoWay }]
            },
            new AstNode
            {
                Id = "txtChannel",
                Name = "TxtChannel",
                Type = ControlType.TextBox,
                CanvasLeft = 492,
                CanvasTop = 86,
                Width = 128,
                Height = 34,
                Text = "4",
                Watermark = "RFCOMM Ch (4)",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "ChannelText", Mode = BindingMode.TwoWay }]
            }
        ]
    };

    private static AstNode BuildConnectionCard() => new()
    {
        Id = "cardConnection",
        Name = "CardConnection",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 270,
        Width = 640,
        Height = 98,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblConnTitle",
                Name = "LblConnTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 12,
                Text = "2. 雙裝置連線模式 (Server 監聽 / Client 主動連線)",
                Foreground = "#60A5FA",
                FontSize = 13,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "btnStartServer",
                Name = "BtnStartServer",
                Type = ControlType.Button,
                CanvasLeft = 20,
                CanvasTop = 44,
                Width = 148,
                Height = 36,
                Content = "啟動 Server 監聽",
                Background = "#059669",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "StartServerCommand" }]
            },
            new AstNode
            {
                Id = "btnStopServer",
                Name = "BtnStopServer",
                Type = ControlType.Button,
                CanvasLeft = 178,
                CanvasTop = 44,
                Width = 132,
                Height = 36,
                Content = "停止監聽",
                Background = "#475569",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "StopServerCommand" }]
            },
            new AstNode
            {
                Id = "btnConnect",
                Name = "BtnConnect",
                Type = ControlType.Button,
                CanvasLeft = 324,
                CanvasTop = 44,
                Width = 156,
                Height = 36,
                Content = "Client 連線裝置",
                Background = "#2563EB",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "ConnectCommand" }]
            },
            new AstNode
            {
                Id = "btnDisconnect",
                Name = "BtnDisconnect",
                Type = ControlType.Button,
                CanvasLeft = 490,
                CanvasTop = 44,
                Width = 130,
                Height = 36,
                Content = "中斷連線",
                Background = "#DC2626",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "DisconnectCommand" }]
            }
        ]
    };

    private static AstNode BuildMessagingCard() => new()
    {
        Id = "cardMessaging",
        Name = "CardMessaging",
        Type = ControlType.Border,
        CanvasLeft = 20,
        CanvasTop = 382,
        Width = 640,
        Height = 132,
        Background = "#1E293B",
        BorderBrush = "#334155",
        BorderThickness = new ThicknessModel(1, 1, 1, 1),
        CornerRadius = new CornerRadiusModel(10, 10, 10, 10),
        Children =
        [
            new AstNode
            {
                Id = "lblMsgTitle",
                Name = "LblMsgTitle",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 12,
                Text = "3. UTF-8 藍牙雙向資料傳送與即時回顯",
                Foreground = "#60A5FA",
                FontSize = 13,
                FontWeight = "Bold"
            },
            new AstNode
            {
                Id = "txtOutgoing",
                Name = "TxtOutgoing",
                Type = ControlType.TextBox,
                CanvasLeft = 20,
                CanvasTop = 42,
                Width = 468,
                Height = 36,
                Text = "Hello from AFG Bluetooth Peer!",
                Watermark = "輸入要透過藍牙傳送的訊息...",
                Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "OutgoingMessage", Mode = BindingMode.TwoWay }]
            },
            new AstNode
            {
                Id = "btnSend",
                Name = "BtnSend",
                Type = ControlType.Button,
                CanvasLeft = 498,
                CanvasTop = 42,
                Width = 122,
                Height = 36,
                Content = "傳送訊息",
                Background = "#7C3AED",
                Foreground = "#FFFFFF",
                Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "SendMessageCommand" }]
            },
            new AstNode
            {
                Id = "lblLastRx",
                Name = "LblLastRx",
                Type = ControlType.TextBlock,
                CanvasLeft = 20,
                CanvasTop = 90,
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
            CustomProjectName: document.ProjectName ?? "BluetoothPeerShowcase"
        );
        await exportService.ExportToFolderAsync(document, outputDirectory, options);
    }
}
