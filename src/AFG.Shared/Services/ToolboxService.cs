// filepath: src/AFG.Shared/Services/ToolboxService.cs
namespace AFG.Shared.Services;

/// <summary>
/// 提供依語意分類之標準 Avalonia 控制項工具箱清單服務（涵蓋全部 ControlType 與中英文搜尋別名）。
/// </summary>
public static class ToolboxService
{
    public const string CategoryCommon = "常用控制項";
    public const string CategoryDataAndSelection = "資料與選擇";
    public const string CategoryMedia = "圖片與多媒體";
    public const string CategoryLayout = "佈局容器";
    public const string CategoryDialogs = "對話方塊";
    public const string CategorySystemAndServices = "系統與服務";

    /// <summary>
    /// 工具箱預設分類顯示順序。
    /// </summary>
    public static IReadOnlyList<string> CategoryOrder { get; } =
    [
        CategoryCommon,
        CategoryDataAndSelection,
        CategoryMedia,
        CategoryLayout,
        CategoryDialogs,
        CategorySystemAndServices
    ];

    /// <summary>
    /// 啟動時預設展開之分類集合。
    /// </summary>
    public static IReadOnlySet<string> DefaultExpandedCategories { get; } =
        new HashSet<string>(StringComparer.Ordinal)
        {
            CategoryCommon,
            CategoryLayout
        };

    private static readonly ImmutableList<ToolboxItem> Items =
    [
        // 常用控制項 (7)
        new("Button", CategoryCommon, ControlType.Button, "Btn", 120, 35, "Button", "按鈕 確認 送出 觸發 click submit"),
        new("TextBox", CategoryCommon, ControlType.TextBox, "Txt", 180, 32, "TextBox", "文字輸入 輸入框 文字欄位 input edit text"),
        new("TextBlock", CategoryCommon, ControlType.TextBlock, "Lbl", 120, 24, "TextBlock", "文字 標籤 靜態文字 說明 label caption"),
        new("CheckBox", CategoryCommon, ControlType.CheckBox, "Chk", 120, 28, "CheckBox", "核取方塊 勾選 複選 toggle check"),
        new("RadioButton", CategoryCommon, ControlType.RadioButton, "Rad", 120, 28, "RadioButton", "單選按鈕 選項 radio option"),
        new("Slider", CategoryCommon, ControlType.Slider, "Sld", 180, 30, null, "滑桿 數值調整 拉桿 range track"),
        new("ProgressBar", CategoryCommon, ControlType.ProgressBar, "Prg", 180, 20, null, "進度條 載入 百分比 loading progress"),

        // 資料與選擇 (5)
        new("ComboBox", CategoryDataAndSelection, ControlType.ComboBox, "Cbo", 150, 32, "Option 1", "下拉選單 組合框 選擇 dropdown select"),
        new("ListBox", CategoryDataAndSelection, ControlType.ListBox, "Lst", 180, 120, null, "清單 清單方塊 列表 list items"),
        new("DataGrid", CategoryDataAndSelection, ControlType.DataGrid, "Dgd", 400, 220, null, "表格 資料格 資料表 報表 table grid rows columns"),
        new("DatePicker", CategoryDataAndSelection, ControlType.DatePicker, "Dtp", 200, 32, null, "日期 日曆 日期選擇 date calendar"),
        new("TimePicker", CategoryDataAndSelection, ControlType.TimePicker, "Tmp", 200, 32, null, "時間 時鐘 時間選擇 time clock"),

        // 圖片與多媒體 (3)
        new("PictureBox", CategoryMedia, ControlType.PictureBox, "Pic", 200, 150, "PictureBox", "圖片 相片 點陣圖 畫布影像 picture photo bitmap"),
        new("Image", CategoryMedia, ControlType.Image, "Img", 200, 150, null, "影像 圖片 圖示 image photo icon"),
        new("MediaPlayer", CategoryMedia, ControlType.MediaPlayer, "Ply", 320, 240, "MediaPlayer", "播放器 影片 影音 多媒體 video audio media"),

        // 佈局容器 (7)
        new("Grid", CategoryLayout, ControlType.Grid, "Grd", 400, 300, null, "網格 格線 版面 容器 layout rows columns"),
        new("StackPanel", CategoryLayout, ControlType.StackPanel, "Stk", 300, 200, null, "堆疊 垂直 水平 容器 stack linear layout"),
        new("Canvas", CategoryLayout, ControlType.Canvas, "Cvs", 400, 300, null, "畫布 自由座標 絕對定位 容器 freeform layout"),
        new("DockPanel", CategoryLayout, ControlType.DockPanel, "Dck", 400, 300, null, "停靠 版面 容器 dock layout"),
        new("WrapPanel", CategoryLayout, ControlType.WrapPanel, "Wrp", 300, 200, null, "換行 自動排列 流式 容器 wrap flow layout"),
        new("ScrollViewer", CategoryLayout, ControlType.ScrollViewer, "Scr", 300, 200, null, "捲動 滾動條 容器 scroll overflow"),
        new("Border", CategoryLayout, ControlType.Border, "Brd", 200, 150, null, "邊框 卡片 外框 容器 card panel frame"),

        // 對話方塊 (3)
        new("OpenFileDialog", CategoryDialogs, ControlType.OpenFileDialog, "Ofd", 150, 40, "開啟檔案 (OpenFileDialog)", "開啟檔案 檔案選擇 彈窗 dialog open file"),
        new("SaveFileDialog", CategoryDialogs, ControlType.SaveFileDialog, "Sfd", 150, 40, "儲存檔案 (SaveFileDialog)", "儲存檔案 存檔 彈窗 dialog save file"),
        new("MessageBox", CategoryDialogs, ControlType.MessageBox, "Msg", 150, 40, "訊息方塊 (MessageBox)", "訊息 提示 對話框 彈窗 警告 alert confirm dialog"),

        // 系統與服務 (6)
        new("DispatcherTimer", CategorySystemAndServices, ControlType.DispatcherTimer, "Tmr", 150, 40, "計時器 (Timer)", "計時 計時器 定時器 排程 timer interval"),
        new("BackgroundWorker", CategorySystemAndServices, ControlType.BackgroundWorker, "Bgw", 150, 40, "背景工作 (Worker)", "背景工作 執行緒 非同步 任務 worker async thread"),
        new("BluetoothClient", CategorySystemAndServices, ControlType.BluetoothClient, "Ble", 150, 40, "藍牙通訊 (BLE)", "藍牙 低功耗藍牙 無線通訊 bluetooth ble hardware"),
        new("SerialPortService", CategorySystemAndServices, ControlType.SerialPortService, "Com", 150, 40, "序列埠 (COM)", "序列埠 通訊埠 硬體 serial com rs232 uart"),
        new("DebugConsole", CategorySystemAndServices, ControlType.DebugConsole, "Dbg", 400, 180, "Debug Console", "除錯 主控台 日誌 log console debug"),
        new("LogicFunction", CategorySystemAndServices, ControlType.LogicFunction, "Fn", 180, 50, "業務邏輯 (LogicFunction)", "業務邏輯 函數 服務 跨語言 function service logic")
    ];

    public static IReadOnlyList<ToolboxItem> GetAvailableItems() => Items;
}
