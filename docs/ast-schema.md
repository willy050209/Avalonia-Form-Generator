# UI AST Schema 規格與資料模型 (AST Metadata Schema)

本文檔定義 **Avalonia Form Generator (AFG)** 中介語意樹 (UI Metadata AST) 的 JSON 結構規範、節點定義、多表單專案定義與儲存格式 (`.afg.json`)。

---

## 1. 根文件綱要 (FormDocument Schema)

`.afg.json` 為 AFG 專案儲存單一表單的中介格式，定義了表單的全域設定與根節點：

```json
{
  "schemaVersion": "1.0",
  "projectName": "InventoryApp",
  "rootNamespace": "InventoryApp.Views",
  "viewClassName": "UserFormView",
  "viewModelClassName": "UserFormViewModel",
  "title": "使用者表單",
  "backgroundColor": "#FFFFFF",
  "canvasWidth": 390.0,
  "canvasHeight": 844.0,
  "minWidth": 320.0,
  "minHeight": 480.0,
  "maxWidth": null,
  "maxHeight": null,
  "windowStartupLocation": "CenterScreen",
  "windowState": "Normal",
  "canResize": true,
  "topmost": false,
  "showInTaskbar": true,
  "icon": "Assets/app_icon.ico",
  "systemDecorations": "Full",
  "targetLanguage": "CSharp",
  "architectureMode": "Hybrid",
  "enableDependencyInjection": true,
  "useCompiledBindings": false,
  "injectedServices": [
    {
      "interfaceName": "IUserService",
      "implementationName": "UserService"
    }
  ],
  "logicServices": [
    {
      "serviceName": "OrderCalculator",
      "namespace": "App.Services",
      "language": "CSharp",
      "description": "訂單金額與折扣計算服務",
      "functions": [
        {
          "name": "CalculateTotal",
          "returnType": "decimal",
          "isAsync": false,
          "description": "計算訂單總金額",
          "parameters": [
            { "name": "unitPrice", "type": "decimal", "description": "單價" },
            { "name": "quantity", "type": "int", "description": "數量" },
            { "name": "discountRate", "type": "decimal", "defaultValue": "0m", "description": "折扣率" }
          ],
          "customImplementation": "return (unitPrice * quantity) * (1m - discountRate);"
        }
      ]
    }
  ],
  "rootNode": { ... }
}
```

### 欄位定義

| 屬性名稱 | 型別 | 預設值 | 說明 |
| :--- | :--- | :--- | :--- |
| `schemaVersion` | `string` | `"1.0"` | AFG Schema 版本號 |
| `projectName` | `string?` | `null` | 匯出方案與專案名稱（若未指定則自動由 `viewClassName` 推斷，例如 `MainFormApp`） |
| `rootNamespace` | `string` | `"GeneratedApp.Views"` | 生成程式碼類別的命名空間 |
| `viewClassName` | `string` | `"MainFormView"` | 生成的 View 類別名稱 |
| `viewModelClassName` | `string` | `"MainFormViewModel"` | 生成的 ViewModel 類別名稱 |
| `targetLanguage` | `TargetLanguage` | `CSharp` | 目標語言選項 (`CSharp`, `FSharp`, `VisualBasic`, `Cpp`) |
| `architectureMode` | `ArchitectureMode` | `Hybrid` | 代碼架構模式 (`Hybrid`, `CodeBehind`, `PureMvvm`) |
| `title` | `string` | `"Avalonia Form"` | 視窗/表單標題 |
| `backgroundColor` | `string?` | `null` | 表單與視窗背景色彩代碼（例如 `#FFFFFF`, `#1E1E2E`） |
| `canvasWidth` | `double` | `800.0` | 設計畫布寬度 (px) |
| `canvasHeight` | `double` | `600.0` | 設計畫布高度 (px) |
| `minWidth` | `double?` | `null` | 視窗最小寬度限制 (px) |
| `minHeight` | `double?` | `null` | 視窗最小高度限制 (px) |
| `maxWidth` | `double?` | `null` | 視窗最大寬度限制 (px) |
| `maxHeight` | `double?` | `null` | 視窗最大高度限制 (px) |
| `windowStartupLocation` | `WindowStartupLocation` | `CenterScreen` | 視窗啟動定位位置 (`CenterScreen`, `CenterOwner`, `Manual`) |
| `windowState` | `WindowState` | `Normal` | 視窗初始顯示狀態 (`Normal`, `Maximized`, `Minimized`, `FullScreen`) |
| `canResize` | `bool` | `true` | 是否允許使用者拉伸縮放視窗大小 |
| `topmost` | `bool` | `false` | 是否視窗永遠置頂 |
| `showInTaskbar` | `bool` | `true` | 是否在作業系統工作列中顯示圖示與標籤 |
| `icon` | `string?` | `null` | 視窗圖示路徑（支援本機檔案或 Assets 相對資源） |
| `systemDecorations` | `SystemDecorations` | `Full` | 系統標題列與邊框裝飾樣式 (`Full`, `None`, `BorderOnly`) |
| `enableDependencyInjection` | `bool` | `true` | 是否在此表單啟用相依性注入架構配置 |
| `useCompiledBindings` | `bool` | `true` | 是否生成強型別編譯綁定 (Compiled / Lambda Bindings) 語法（預設為 true） |
| `injectedServices` | `Array<ServiceDependencyDefinition>` | `[]` | 注入至此 ViewModel 的自訂服務相依性清單 |
| `logicServices` | `Array<LogicServiceDefinition>` | `[]` | 關聯至此表單之獨立業務邏輯服務清單（支援多語言、獨立命名空間與函數定義） |
| `events` | `Array<EventMappingDefinition>` | `[]` | 表單與視窗層級全域生命週期與互動事件掛載清單（例如 `Loaded`, `PointerPressed`, `SizeChanged`） |
| `rootNode` | `AstNode` | *(Canvas 根節點)* | 頂層容器節點 |

---

## 2. 多表單專案綱要 (FormProjectDefinition Schema)

多表單專案聚合多個 `FormDocument` 與全域 `LogicServices`，並在匯出時建立 `INavigationService` 支援跨表單導航：

```csharp
public sealed record FormProjectDefinition
{
    public string ProjectName { get; init; } = "MainFormApp";
    public string RootNamespace { get; init; } = "MainFormApp";
    public string Title { get; init; } = "Avalonia Application";
    public string InitialFormName { get; init; } = "MainFormView";
    public TargetLanguage TargetLanguage { get; init; } = TargetLanguage.CSharp;
    public ImmutableList<FormDocument> Documents { get; init; } = [];
    public ImmutableList<LogicServiceDefinition> LogicServices { get; init; } = [];
}
```

### 2.1 向下相容序列化 (`AfgSerializer`)
- `SerializeProject(FormProjectDefinition project)`：輸出完整多表單專案 JSON（包含 `documents` 陣列）。
- `DeserializeProject(string json)`：檢查 JSON 根物件是否包含 `documents` 陣列屬性（不分大小寫）；若偵測為舊版單表單 `FormDocument` 格式，自動透過 `FormProjectDefinition.FromSingleDocument(doc)` 包裝升級，確保 100% 向下相容。

### 2.2 專案層級驗證規則 (`AstValidator.ValidateProject`)
存檔與匯出前彙整各表單的 `ValidateDocument(doc)` 結果，並額外檢核以下規則：
- **`AFG401`**：`Documents` 清單為空（多表單專案至少必須包含一張表單）。
- **`AFG402`**：發現重複的表單 `ViewClassName`（不分大小寫）。
- **`AFG403`**：發現重複的 `ViewModelClassName`（不分大小寫）。
- **`AFG404`**：`InitialFormName` 為空或不存在於 `Documents` 清單中。
- **`AFG405`**：控制項或表單事件的 `Navigation.Mode` 為 `Navigate`、`ShowWindow` 或 `ShowDialog` 時，`TargetFormName` 為空或不存在於專案中（`None` 與 `GoBack` 不需指定目標表單）。

---

## 3. 業務邏輯服務與函數綱要 (Logic Services & Functions Schema)

### 3.1 `LogicServiceDefinition`
```csharp
public sealed record LogicServiceDefinition
{
    public string ServiceName { get; init; } = "AppLogicService";
    public string Namespace { get; init; } = "App.Services";
    public TargetLanguage Language { get; init; } = TargetLanguage.CSharp;
    public string? Description { get; init; }
    public ImmutableList<LogicFunctionDefinition> Functions { get; init; } = [];

    public string InterfaceName => ServiceName.StartsWith('I') ? ServiceName : $"I{ServiceName}";
}
```

### 3.2 `LogicFunctionDefinition`
```csharp
public sealed record LogicFunctionDefinition
{
    public string Name { get; init; } = "ExecuteLogic";
    public string ReturnType { get; init; } = "void";
    public bool IsAsync { get; init; }
    public string? Description { get; init; }
    public string? CustomImplementation { get; init; }
    public ImmutableList<FunctionParameter> Parameters { get; init; } = [];
}
```

### 3.3 `FunctionParameter`
```csharp
public sealed record FunctionParameter
{
    public string Name { get; init; } = "param";
    public string Type { get; init; } = "string";
    public string? DefaultValue { get; init; }
    public string? Description { get; init; }
}
```

---

## 3. 節點綱要 (AstNode Schema)

每個 UI 控制項、容器或不可視元件皆表示為一個不可變的 `AstNode` 結構：

```json
{
  "id": "e9b20723a1b44c688849b2053158cda8",
  "name": "loginButton",
  "type": "button",
  "width": 120.0,
  "height": 35.0,
  "margin": {
    "left": 10.0,
    "top": 5.0,
    "right": 10.0,
    "bottom": 5.0
  },
  "horizontalAlignment": "center",
  "verticalAlignment": "center",
  "opacity": 1.0,
  "isEnabled": true,
  "isVisible": true,
  "background": "#1E293B",
  "foreground": "#FFFFFF",
  "borderBrush": "#3B82F6",
  "borderThickness": {
    "left": 2.0,
    "top": 2.0,
    "right": 2.0,
    "bottom": 2.0
  },
  "cornerRadius": {
    "topLeft": 8.0,
    "topRight": 8.0,
    "bottomRight": 8.0,
    "bottomLeft": 8.0
  },
  "boxShadow": {
    "offsetX": 0.0,
    "offsetY": 4.0,
    "blur": 12.0,
    "spread": 0.0,
    "color": "#40000000",
    "isInset": false
  },
  "canvasLeft": 100.0,
  "canvasTop": 80.0,
  "gridRow": 0,
  "gridColumn": 0,
  "gridRowSpan": 1,
  "gridColumnSpan": 1,
  "content": "登入",
  "source": "assets/logo.png",
  "useRelativePath": true,
  "initBitmap": false,
  "bitmapBackgroundColor": "#F0F0F0",
  "bindings": [
    {
      "targetProperty": "IsEnabled",
      "viewModelProperty": "CanLogin",
      "customDataType": "bool",
      "mode": "oneWay"
    }
  ],
  "events": [
    {
      "eventName": "Click",
      "commandProperty": "LoginCommand",
      "isAsync": true
    }
  ],
  "children": []
}
```

### 支援之控制項類型 (`ControlType`)

- **基本控制項**：`Button`, `TextBox`, `TextBlock`, `CheckBox`, `RadioButton`, `ComboBox`, `ListBox`, `DatePicker`, `TimePicker`, `Slider`, `ProgressBar`, `DataGrid`, `Image`, `PictureBox`, `Border`。
- **多媒體控制項**：`MediaPlayer`（支援本地與雲端 URL 串流資源、播放、暫停、停止、音量、進度與當前影格截圖 `CaptureFrame` 轉 `Bitmap`）。
- **佈局容器**：`Canvas`, `Grid`, `StackPanel`, `DockPanel`, `WrapPanel`, `ScrollViewer`。
- **除錯與日誌元件**：DebugConsole（內建深色主控台外觀、Clear 按鈕與日誌 ItemsSource 綁定）
- **對話方塊元件**：`OpenFileDialog`, `SaveFileDialog`, `MessageBox`。
- **不可視元件與通訊服務**：`DispatcherTimer`, `BackgroundWorker`, `BluetoothClient`, `SerialPortService`。
- **業務邏輯函數元件**：`LogicFunction`（工具箱「業務邏輯」元件，專門依設定的路徑、名稱、命名空間、程式語言 [C#, F#, VB, C++] 與參數生成業務邏輯原型，具備同路徑同服務自動合併與跨語言專案配置能力）。

---

## 4. 資料綁定與事件映射結構

### 4.1 `BindingDefinition`
- `targetProperty`: View 端屬性（如 `Text`, `IsEnabled`, `IsChecked`, `Value`, `Width`, `Height`, `Opacity`, `Source`, `Stretch`, `Background`, `Foreground`）。
- `viewModelProperty`: ViewModel 端屬性名稱（如 `Username`, `CanSubmit`, `TotalAmount`, `ItemsList`, `UserProfileImage`）。
- `customDataType`: 自訂 C# 型別（如 `string`, `int`, `decimal`, `bool`, `Avalonia.Media.IImage`, `Avalonia.Media.Stretch`, `DateTime?`, `ObservableCollection<string>`）。若未指定則自動根據 TargetProperty 推斷。
- `mode`: `default` | `oneWay` | `twoWay` | `oneTime` | `oneWayToSource`。

### 4.2 `EventMappingDefinition`、`EventParameterDefinition` 與專屬事件目錄 (`ControlEventCatalog`)

#### `EventParameterDefinition` 參數定義
```csharp
public sealed record EventParameterDefinition(
    string Name,                     // 參數識別名稱（如 "sender", "e", "filePath", "result"）
    string Type = "object?",         // C# 型別（如 "object?", "RoutedEventArgs", "string?", "bool?"）
    string? ValueOrPath = null,      // 傳遞常數值或 ViewModel 屬性路徑（若為 null 則傳遞原生事件參數）
    bool IsConstant = false          // 是否為常數字串
);
```

#### 控制項專屬事件與預設參數清單
每個控制項僅提供其專屬支援的事件清單與對應的專屬 EventArgs 型別，防止跨事件選取無關的參數型別：
- **`Button`**：`Click`, `Tapped`, `DoubleTapped`, `PointerPressed`, `PointerReleased`, `KeyDown`, `KeyUp`（預設包含 `(sender, object?)` 與 `(e, RoutedEventArgs)`）
- **`TextBox`**：`TextChanged`, `KeyDown`, `KeyUp`, `GotFocus`, `LostFocus`, `PointerPressed`（預設包含 `(sender, object?)` 與 `(e, TextChangedEventArgs)` 或專屬事件參數）
- **`TextBlock`**：`Tapped`, `DoubleTapped`, `PointerPressed`, `PointerReleased`（預設包含 `(sender, object?)` 與 `(e, RoutedEventArgs)`）
- **`CheckBox` / `RadioButton`**：`IsCheckedChanged`, `Checked`, `Unchecked`, `Click`（預設包含 `(sender, object?)` 與 `(e, RoutedEventArgs)`）
- **`ComboBox`**：`SelectionChanged`, `DropDownOpened`, `DropDownClosed`（預設包含 `(sender, object?)` 與 `(e, SelectionChangedEventArgs)`）
- **`ListBox` / `DataGrid`**：`SelectionChanged`, `DoubleTapped`, `CellEditEnded`
- **`DatePicker` / `TimePicker`**：`SelectedDateChanged` / `SelectedTimeChanged`
- **`Slider` / `ProgressBar`**：`ValueChanged`（預設包含 `(sender, object?)` 與 `(e, RangeBaseValueChangedEventArgs)`）
- **`ScrollViewer`**：`ScrollChanged`, `PointerPressed`, `PointerReleased`
- **`PictureBox`** (圖片方塊 / Image)：`Click`, `DoubleClick`, `Tapped`, `DoubleTapped`, `PointerPressed`, `PointerReleased`, `LoadCompleted`, `SizeModeChanged`
- **`Border` / 佈局容器**：`PointerPressed`, `PointerReleased`, `Tapped`, `DoubleTapped`

#### 除錯主控台專屬事件
- **DebugConsole** (內嵌日誌主控台)：
  - Cleared：日誌清除回呼事件，預設帶入 (sender, object?)。
  - Tapped / PointerPressed：點擊日誌面板回呼。

#### 對話方塊元件專屬事件
- **`OpenFileDialog`** (開啟檔案對話方塊)：
  - `FileOk`：檔案選擇確認回呼（預設傳入 `(sender, object?)` 與 `(filePath, string?)`）。
- **`SaveFileDialog`** (儲存檔案對話方塊)：
  - `FileOk`：儲存路徑確認回呼（預設傳入 `(sender, object?)` 與 `(filePath, string?)`）。
- **`MessageBox`** (訊息方塊)：
  - `Confirmed`：對話框按鈕確認回呼（預設傳入 `(sender, object?)` 與 `(result, bool?)`）。

#### 不可視元件與通訊硬體專屬回呼 (Callbacks)
- **`DispatcherTimer`** (計時器)：
  - `Tick`：定時觸發回呼（預設傳入 `(sender, object?)` 與 `(e, EventArgs)`）。
- **`BackgroundWorker`** (背景工作執行緒)：
  - `DoWork`：背景工作執行回呼（預設傳入 `(sender, object?)` 與 `(e, DoWorkEventArgs)`）。
  - `ProgressChanged`：工作進度回報回呼（預設傳入 `(sender, object?)` 與 `(e, ProgressChangedEventArgs)`）。
  - `RunWorkerCompleted`：背景作業完成回呼（預設傳入 `(sender, object?)` 與 `(e, RunWorkerCompletedEventArgs)`）。
- **`BluetoothClient`** (跨平台低功耗藍牙 BLE)：
  - `DeviceDiscovered`：發現周邊裝置回呼。
  - `Connected`：連線成功建立回呼。
  - `Disconnected`：連線中斷回呼。
  - `DataReceived`：接收到藍牙特徵值傳輸資料回呼（預設傳入 `(sender, object?)` 與 `(data, string)`）。
- **`SerialPortService`** (序列埠 RS-232 / UART)：
  - `DataReceived`：收到序列埠串流資料回呼（預設傳入 `(sender, object?)` 與 `(data, string)`）。
  - `ErrorReceived`：序列埠通訊錯誤回呼。
  - `PinChanged`：Pin 狀態訊號變更回呼。

- `commandProperty`: ViewModel 端的 Command 屬性名稱（如 `SubmitCommand`, `DataReceivedCommand`, `FileOpenedCommand`）。
- `parameters`: 多參數配置清單。生成器會自動將多參數包裝為可空的 `ValueTuple`，並在 View 端透過 `ExecuteCommandWithArgs` 或 ViewModel 建構子精準傳遞。
- `isAsync`: `bool`（預設 `true`）。指定是否生成非同步 `async Task ...Async()` 方法或同步 `void ...()` 方法。不可視元件與對話方塊事件將在 ViewModel 建構子內自動訂閱並調用對應之 RelayCommand。
- `navigation`: 選填的 `NavigationActionDefinition?`（預設 `null`，維持向下相容並納入 `Equals` 與 `GetHashCode`）：

```csharp
public enum NavigationMode
{
    None,
    Navigate,    // 切換至目標表單並推入導覽堆疊
    GoBack,      // 返回上一張表單
    ShowWindow,  // 以獨立視窗開啟（Desktop 專用；行動端自動降級 NavigateTo）
    ShowDialog   // 以強制回應彈窗開啟（Desktop 專用；行動端自動降級 NavigateTo）
}

public sealed record NavigationActionDefinition(
    NavigationMode Mode = NavigationMode.None,
    string? TargetFormName = null,
    string? ParameterExpression = null);
```

---

## 6. 執行期即時動態預覽引擎 (FormRuntimePreviewBuilder)

為了讓使用者在設計階段能即時預覽表單的真實互動外觀，AFG 提供了 `FormRuntimePreviewBuilder` 動態控制項生成引擎，直接由記憶體中的 AST 語意樹動態生成 Avalonia 視覺控制項階層：

### 6.1 非可視服務元件自動過濾
在執行期預覽視窗 (`FormPreviewWindow`) 中，為了達到 100% 運行期外觀還原，所有非可視元件將由 `IsNonVisualComponent(ControlType type)` 自動識別並排除：
- 排除對象：`DispatcherTimer`, `BackgroundWorker`, `BluetoothClient`, `SerialPortService`, `OpenFileDialog`, `SaveFileDialog`, `MessageBox`, `LogicFunction`。
- 這些元件在設計畫布上以視覺卡片呈現，但在獨立預覽視窗中直接返回 `null`，不生成任何視覺佔位符。

### 6.2 完整互動性保證
所有生成之視覺控制項均明確設置 `IsHitTestVisible = true`：
- 使用者可在預覽視窗內直接輸入打字 (`TextBox`)、點選與觸發按鈕動畫 (`Button`)、勾選切換 (`CheckBox`, `RadioButton`)、拖曳滑動條 (`Slider`)、展開下拉選單 (`ComboBox`)、切換清單選取 (`ListBox`) 與點選清除日誌 (`DebugConsole`)。

### 6.3 抽象預覽服務 (`IPreviewWindowService`) 與多表單互動預覽
遵循 MVVM 與跨平台原則，將多視窗生命週期抽象於 `AFG.Shared`，並於桌面端 `AFG.Desktop` 實作：
- `OpenOrFocusCodePreview(MainViewModel)`：單例開啟或聚焦置頂獨立程式碼預覽視窗。
- `OpenOrFocusFormPreview(FormDocument)` / `OpenOrFocusFormPreview(FormProjectDefinition)`：單例開啟或聚焦置頂獨立表單執行期預覽視窗（保留單表單舊重載相容性）。
- `UpdateCodePreview` / `UpdateFormPreview(FormDocument)` / `UpdateFormPreview(FormProjectDefinition)`：當主工作區屬性、階層或多表單清單變更時即時推播刷新。
- `FormRuntimePreviewBuilder.BuildRuntimeControlTree(FormDocument doc, Action<NavigationActionDefinition>? onNavigate)`：保留單參數重載，並於傳入 `onNavigate` 時自動在具備導覽動作之 `Button.Click` 上掛載跳轉回呼。
- `FormPreviewWindow` 載入 `FormProjectDefinition` 時會於多表單模式顯示頂部精簡 `PreviewNavBar`（含返回按鈕與當前表單名稱），並維護 `_previewHistory` 堆疊、`ShowWindow` 子視窗與 `ShowDialog` 強制回應視窗模擬（測試環境透過內部 `TestShowDialogAsync` 掛鉤避免無頭模式阻塞）。

